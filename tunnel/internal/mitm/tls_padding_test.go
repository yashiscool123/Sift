package mitm

import (
	"bytes"
	"crypto/tls"
	"encoding/binary"
	"io"
	"net"
	"sync"
	"testing"
	"time"
)

type recordingConn struct {
	net.Conn
	mu        sync.Mutex
	buf       bytes.Buffer
	recording bool
}

func (r *recordingConn) Write(p []byte) (int, error) {
	r.mu.Lock()
	if r.recording {
		r.buf.Write(p)
	}
	r.mu.Unlock()
	return r.Conn.Write(p)
}

func TestTLSPadConnPadsTLS13ApplicationRecords(t *testing.T) {
	pki := newTestPKI(t)
	cert := pki.leaf(t, "pad.test")
	rawClient, rawServer := net.Pipe()
	rec := &recordingConn{Conn: rawServer}
	pad := newTLSPadConn(rec)
	keyLog := &keyLogCapture{}
	srv := tls.Server(pad, &tls.Config{
		Certificates:           []tls.Certificate{cert},
		KeyLogWriter:           keyLog,
		MinVersion:             tls.VersionTLS13,
		MaxVersion:             tls.VersionTLS13,
		SessionTicketsDisabled: true,
	})
	cli := tls.Client(rawClient, &tls.Config{
		InsecureSkipVerify: true,
		MinVersion:         tls.VersionTLS13,
		MaxVersion:         tls.VersionTLS13,
	})
	defer cli.Close()
	defer srv.Close()

	var wg sync.WaitGroup
	var srvErr, cliErr error
	wg.Add(2)
	go func() { defer wg.Done(); srvErr = srv.Handshake() }()
	go func() { defer wg.Done(); cliErr = cli.Handshake() }()
	wg.Wait()
	if cliErr != nil || srvErr != nil {
		t.Fatalf("handshake errors: client=%v server=%v", cliErr, srvErr)
	}
	state := srv.ConnectionState()
	if state.Version != tls.VersionTLS13 {
		t.Fatalf("negotiated version %#x, want TLS 1.3", state.Version)
	}
	secret := keyLog.Secret("SERVER_TRAFFIC_SECRET_0")
	if len(secret) == 0 {
		t.Fatal("key log did not capture SERVER_TRAFFIC_SECRET_0")
	}
	if err := pad.Enable(secret, state.CipherSuite); err != nil {
		t.Fatalf("Enable: %v", err)
	}

	rec.mu.Lock()
	rec.recording = true
	rec.buf.Reset()
	rec.mu.Unlock()

	msg := []byte("hello padded tls record")
	writeErr := make(chan error, 1)
	go func() {
		_, err := srv.Write(msg)
		writeErr <- err
	}()
	_ = cli.SetReadDeadline(time.Now().Add(5 * time.Second))
	got := make([]byte, len(msg))
	if _, err := io.ReadFull(cli, got); err != nil {
		t.Fatalf("client read: %v", err)
	}
	if err := <-writeErr; err != nil {
		t.Fatalf("server write: %v", err)
	}
	if !bytes.Equal(got, msg) {
		t.Fatalf("client got %q, want %q", got, msg)
	}

	rec.mu.Lock()
	raw := append([]byte(nil), rec.buf.Bytes()...)
	rec.mu.Unlock()
	if len(raw) < 5 || raw[0] != 23 {
		t.Fatalf("captured %d bytes, expected an application_data record", len(raw))
	}
	recordLen := int(binary.BigEndian.Uint16(raw[3:5]))
	if recordLen+5 != len(raw) {
		t.Fatalf("record length header=%d, captured=%d", recordLen, len(raw))
	}
	if recordLen < tlsRecordPaddingBlock {
		t.Fatalf("TLS record ciphertext length %d was not padded to the %d-byte bucket", recordLen, tlsRecordPaddingBlock)
	}
}
