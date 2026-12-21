package mitm

import (
	"crypto/aes"
	stdcipher "crypto/cipher"
	"crypto/sha256"
	"crypto/sha512"
	"crypto/tls"
	"encoding/binary"
	"encoding/hex"
	"fmt"
	"hash"
	"io"
	"net"
	"strings"
	"sync"

	"golang.org/x/crypto/chacha20poly1305"
	"golang.org/x/crypto/hkdf"
)

// tlsRecordPaddingBlock is the bucket size TLS 1.3 application-data records
// are padded to. Hiding the exact plaintext length makes page-load record
// sizes much less identifying while keeping overhead modest.
const tlsRecordPaddingBlock = 512

// keyLogCapture implements io.Writer for tls.Config.KeyLogWriter so the MITM
// can read the negotiated TLS 1.3 application traffic secrets from its own
// client/server TLS connections. Secrets never leave the process.
type keyLogCapture struct {
	mu      sync.Mutex
	secrets map[string][]byte
}

func (k *keyLogCapture) Write(p []byte) (int, error) {
	k.mu.Lock()
	defer k.mu.Unlock()
	if k.secrets == nil {
		k.secrets = make(map[string][]byte)
	}
	for _, line := range strings.Split(string(p), "\n") {
		fields := strings.Fields(line)
		if len(fields) < 3 {
			continue
		}
		secret, err := hex.DecodeString(fields[2])
		if err != nil || len(secret) == 0 {
			continue
		}
		k.secrets[fields[0]] = secret
	}
	return len(p), nil
}

func (k *keyLogCapture) Secret(label string) []byte {
	k.mu.Lock()
	defer k.mu.Unlock()
	s := k.secrets[label]
	if len(s) == 0 {
		return nil
	}
	out := make([]byte, len(s))
	copy(out, s)
	return out
}

// tlsPadConn sits under a crypto/tls Conn. Once Enable is called it decrypts
// outgoing TLS 1.3 application-data records with the negotiated write secret,
// inserts RFC 8446 zero padding before the inner content type to reach a fixed
// 512-byte bucket, and re-encrypts the record with the same key and sequence
// number. Non-application records pass through unchanged.
type tlsPadConn struct {
	net.Conn

	mu       sync.Mutex
	enabled  bool
	suite    uint16
	secret   []byte
	hashFn   func() hash.Hash
	aead     stdcipher.AEAD
	iv       [12]byte
	seq      uint64
	padBlock int
}

func newTLSPadConn(conn net.Conn) *tlsPadConn {
	return &tlsPadConn{Conn: conn, padBlock: tlsRecordPaddingBlock}
}

type tls13Params struct {
	keyLen  int
	hashFn  func() hash.Hash
	newAEAD func(key []byte) (stdcipher.AEAD, error)
}

func tls13ParamsForSuite(suite uint16) (tls13Params, bool) {
	switch suite {
	case tls.TLS_AES_128_GCM_SHA256:
		return tls13Params{keyLen: 16, hashFn: sha256.New, newAEAD: newAESGCM}, true
	case tls.TLS_AES_256_GCM_SHA384:
		return tls13Params{keyLen: 32, hashFn: sha512.New384, newAEAD: newAESGCM}, true
	case tls.TLS_CHACHA20_POLY1305_SHA256:
		return tls13Params{keyLen: 32, hashFn: sha256.New, newAEAD: func(key []byte) (stdcipher.AEAD, error) {
			return chacha20poly1305.New(key)
		}}, true
	default:
		return tls13Params{}, false
	}
}

func newAESGCM(key []byte) (stdcipher.AEAD, error) {
	block, err := aes.NewCipher(key)
	if err != nil {
		return nil, err
	}
	return stdcipher.NewGCM(block)
}

func expandLabel(hashFn func() hash.Hash, secret []byte, label string, length int) ([]byte, error) {
	fullLabel := "tls13 " + label
	info := make([]byte, 2+1+len(fullLabel)+1)
	binary.BigEndian.PutUint16(info[0:2], uint16(length))
	info[2] = byte(len(fullLabel))
	copy(info[3:], fullLabel)
	info[3+len(fullLabel)] = 0
	out := make([]byte, length)
	if _, err := io.ReadFull(hkdf.Expand(hashFn, secret, info), out); err != nil {
		return nil, err
	}
	return out, nil
}

// Enable derives the TLS 1.3 write key/IV from secret and turns on record
// padding. It must be called after the handshake and before application data
// is written. Unsupported cipher suites leave padding disabled.
func (c *tlsPadConn) Enable(secret []byte, suite uint16) error {
	params, ok := tls13ParamsForSuite(suite)
	if !ok {
		return fmt.Errorf("unsupported TLS 1.3 cipher suite %#x", suite)
	}
	if len(secret) == 0 {
		return fmt.Errorf("empty traffic secret")
	}
	c.mu.Lock()
	defer c.mu.Unlock()
	c.suite = suite
	c.hashFn = params.hashFn
	c.secret = append([]byte(nil), secret...)
	if err := c.setKeyLocked(params); err != nil {
		return err
	}
	c.seq = 0
	c.enabled = true
	return nil
}

func (c *tlsPadConn) setKeyLocked(params tls13Params) error {
	key, err := expandLabel(params.hashFn, c.secret, "key", params.keyLen)
	if err != nil {
		return err
	}
	iv, err := expandLabel(params.hashFn, c.secret, "iv", 12)
	if err != nil {
		return err
	}
	aead, err := params.newAEAD(key)
	if err != nil {
		return err
	}
	copy(c.iv[:], iv)
	c.aead = aead
	return nil
}

func (c *tlsPadConn) rotateWriteKeyLocked() {
	if c.hashFn == nil || len(c.secret) == 0 {
		return
	}
	params, ok := tls13ParamsForSuite(c.suite)
	if !ok {
		return
	}
	next, err := expandLabel(c.hashFn, c.secret, "traffic upd", c.hashFn().Size())
	if err != nil {
		c.enabled = false
		return
	}
	c.secret = next
	if err := c.setKeyLocked(params); err != nil {
		c.enabled = false
		return
	}
	c.seq = 0
}

func (c *tlsPadConn) Write(p []byte) (int, error) {
	if !c.enabled {
		return c.Conn.Write(p)
	}
	c.mu.Lock()
	defer c.mu.Unlock()
	if !c.enabled || c.aead == nil {
		return c.Conn.Write(p)
	}

	out := make([]byte, 0, len(p)+tlsRecordPaddingBlock)
	rest := p
	for len(rest) >= 5 {
		// crypto/tls writes one record per Write call, but loop over records so
		// coalesced writes are handled the same way.
		if rest[0] != 23 { // recordTypeApplicationData
			break
		}
		recordLen := int(binary.BigEndian.Uint16(rest[3:5]))
		if recordLen <= 0 || len(rest) < 5+recordLen {
			break
		}
		record := rest[:5+recordLen]
		transformed, keyUpdate, ok := c.processRecordLocked(record)
		if !ok {
			// Key state diverged (for example a peer-initiated key update we
			// could not follow). Stop padding this connection but keep traffic
			// flowing byte-for-byte.
			c.enabled = false
			out = append(out, rest...)
			rest = nil
			break
		}
		out = append(out, transformed...)
		rest = rest[5+recordLen:]
		if keyUpdate {
			c.rotateWriteKeyLocked()
		}
	}
	out = append(out, rest...)
	if _, err := c.Conn.Write(out); err != nil {
		return 0, err
	}
	return len(p), nil
}

func (c *tlsPadConn) processRecordLocked(record []byte) ([]byte, bool, bool) {
	overhead := c.aead.Overhead()
	if len(record) < 5+overhead {
		return nil, false, false
	}
	nonce := c.iv
	var seqBytes [8]byte
	binary.BigEndian.PutUint64(seqBytes[:], c.seq)
	for i := 0; i < 8; i++ {
		nonce[4+i] ^= seqBytes[i]
	}
	plaintext, err := c.aead.Open(nil, nonce[:], record[5:], record[:5])
	if err != nil {
		return nil, false, false
	}
	c.seq++

	idx := len(plaintext) - 1
	for idx >= 0 && plaintext[idx] == 0 {
		idx--
	}
	if idx < 0 {
		return nil, false, false
	}
	innerType := plaintext[idx]
	if innerType != 23 { // handshake, alert, etc. — pass through unchanged
		keyUpdate := innerType == 22 && isKeyUpdateMessage(plaintext[:idx])
		copied := make([]byte, len(record))
		copy(copied, record)
		return copied, keyUpdate, true
	}

	payload := plaintext[:idx]
	innerLen := len(payload) + 1
	target := innerLen
	if innerLen < 16384 {
		target = ((innerLen + c.padBlock - 1) / c.padBlock) * c.padBlock
		if target > 16384 {
			target = 16384
		}
		if target < innerLen {
			target = innerLen
		}
	}
	inner := make([]byte, target)
	copy(inner, payload)
	// TLSInnerPlaintext = content || type || zeros. The receiver scans
	// backwards over the trailing zeros to find the real content type.
	inner[len(payload)] = 23

	header := make([]byte, 5)
	copy(header, record[:5])
	newLen := target + overhead
	if newLen > 0xffff {
		header = append(header[:0], record[:5]...)
		copy(header, record[:5])
		copied := make([]byte, len(record))
		copy(copied, record)
		return copied, false, true
	}
	binary.BigEndian.PutUint16(header[3:5], uint16(newLen))
	ct := c.aead.Seal(nil, nonce[:], inner, header)
	out := make([]byte, 0, len(header)+len(ct))
	out = append(out, header...)
	out = append(out, ct...)
	return out, false, true
}

// isKeyUpdateMessage reports whether a TLS 1.3 handshake plaintext contains a
// KeyUpdate message (type 24). Go emits a KeyUpdate record only when it rotates
// its write traffic secret, which lets the padder derive the next key too.
func isKeyUpdateMessage(handshake []byte) bool {
	if len(handshake) < 4 {
		return false
	}
	if handshake[0] != 24 {
		return false
	}
	msgLen := int(handshake[1])<<16 | int(handshake[2])<<8 | int(handshake[3])
	return msgLen >= 1 && len(handshake) >= 4+msgLen
}
