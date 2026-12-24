package dns

import (
	"crypto/rand"
	"encoding/binary"
	"fmt"
	"strings"
	"sync"
	"time"

	miekgdns "github.com/miekg/dns"
)

const (
	privacyPadBlock   = 128
	privacyPadMaxSize = 2048
	cacheDefaultTTL   = 60 * time.Second
	cacheMinTTL       = 15 * time.Second
	cacheMaxTTL       = 3600 * time.Second
)

// queryMask records the changes made to a query so the response can be
// restored to the exact form the local resolver client expects.
type queryMask struct {
	originalID  uint16
	originalQ   string
	maskedQ     string
	changed     bool
	questionSet bool
	hadEdns     bool
}

// prepareQuery applies per-query identity masking: a random transaction ID,
// 0x20 case randomization, EDNS Client Subnet removal and EDNS padding.
// On malformed input it returns the original bytes and a nil mask.
func prepareQuery(raw []byte) ([]byte, *queryMask, error) {
	if len(raw) < 12 {
		return raw, nil, fmt.Errorf("dns query too short")
	}
	var msg miekgdns.Msg
	if err := msg.Unpack(raw); err != nil {
		return raw, nil, err
	}
	mask := &queryMask{originalID: msg.Id}
	if len(msg.Question) == 0 {
		return raw, mask, nil
	}
	q := &msg.Question[0]
	mask.originalQ = q.Name
	mask.questionSet = true

	var idBytes [2]byte
	if _, err := rand.Read(idBytes[:]); err == nil {
		msg.Id = binary.BigEndian.Uint16(idBytes[:])
		mask.changed = true
	}

	if randomized, ok := randomizeQNameCase(q.Name); ok {
		q.Name = randomized
		mask.maskedQ = randomized
		mask.changed = true
	}

	opt := msg.IsEdns0()
	mask.hadEdns = opt != nil
	if opt == nil {
		msg.SetEdns0(1232, false)
		opt = msg.IsEdns0()
		mask.changed = true
	}
	if opt != nil {
		filtered := opt.Option[:0]
		for _, o := range opt.Option {
			if _, isSubnet := o.(*miekgdns.EDNS0_SUBNET); !isSubnet {
				filtered = append(filtered, o)
			}
		}
		opt.Option = filtered
	}

	packed, err := msg.Pack()
	if err != nil {
		return raw, mask, err
	}
	if opt != nil {
		block := privacyPadBlock
		for len(packed)+4 > privacyPadMaxSize && block < privacyPadMaxSize {
			block += privacyPadBlock
		}
		target := ((len(packed) + 4 + block - 1) / block) * block
		padLen := target - len(packed) - 4
		if padLen < 0 {
			padLen = 0
		}
		opt.Option = append(opt.Option, &miekgdns.EDNS0_PADDING{Padding: make([]byte, padLen)})
		if padded, perr := msg.Pack(); perr == nil {
			packed = padded
		}
	}
	return packed, mask, nil
}

// randomizeQNameCase flips the case of alphabetic characters in the qname.
// It skips names with escaped bytes to keep the wire format valid.
func randomizeQNameCase(name string) (string, bool) {
	if name == "" || strings.Contains(name, "\\") {
		return name, false
	}
	out := []byte(name)
	bits := make([]byte, (len(out)+7)/8)
	if _, err := rand.Read(bits); err != nil {
		return name, false
	}
	bit := 0
	for i, c := range out {
		if (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') {
			if (bits[bit/8]>>(bit%8))&1 == 1 {
				if c >= 'a' && c <= 'z' {
					out[i] = c - 32
				} else {
					out[i] = c + 32
				}
			}
			bit++
		}
	}
	return string(out), true
}

// restoreResponse puts back the original transaction ID and question name.
// Answer owner names echoed with the randomized case are restored too.
func restoreResponse(rawResp []byte, mask *queryMask) []byte {
	if mask == nil || (!mask.changed && !mask.hadEdns) {
		return rawResp
	}
	var msg miekgdns.Msg
	if err := msg.Unpack(rawResp); err != nil {
		return rawResp
	}
	msg.Id = mask.originalID
	if mask.questionSet {
		if len(msg.Question) > 0 {
			msg.Question[0].Name = mask.originalQ
		}
		if mask.maskedQ != "" {
			for _, rr := range msg.Answer {
				restoreRRName(rr, mask)
			}
			for _, rr := range msg.Ns {
				restoreRRName(rr, mask)
			}
			for _, rr := range msg.Extra {
				restoreRRName(rr, mask)
			}
		}
	}
	restoreResponseEdns(&msg, mask.hadEdns)
	packed, err := msg.Pack()
	if err != nil {
		return rawResp
	}
	return packed
}

// restoreResponseEdns removes EDNS data that only existed for the private
// upstream query. A client that sent no OPT must not get one back, and
// upstream padding is never useful (or wanted) on the local hop.
func restoreResponseEdns(msg *miekgdns.Msg, hadEdns bool) {
	if !hadEdns {
		extra := msg.Extra[:0]
		for _, rr := range msg.Extra {
			if rr != nil && rr.Header().Rrtype == miekgdns.TypeOPT {
				continue
			}
			extra = append(extra, rr)
		}
		msg.Extra = extra
		return
	}
	opt := msg.IsEdns0()
	if opt == nil {
		return
	}
	options := opt.Option[:0]
	for _, o := range opt.Option {
		if _, padding := o.(*miekgdns.EDNS0_PADDING); padding {
			continue
		}
		options = append(options, o)
	}
	opt.Option = options
}

func restoreRRName(rr miekgdns.RR, mask *queryMask) {
	h := rr.Header()
	if strings.EqualFold(h.Name, mask.maskedQ) {
		h.Name = mask.originalQ
	}
	if cname, ok := rr.(*miekgdns.CNAME); ok && strings.EqualFold(cname.Target, mask.maskedQ) {
		cname.Target = mask.originalQ
	}
}

// cacheKey builds a stable lookup key from the semantic query fields.
func cacheKey(rawQuery []byte) string {
	var msg miekgdns.Msg
	if err := msg.Unpack(rawQuery); err != nil || len(msg.Question) == 0 {
		return ""
	}
	q := msg.Question[0]
	do := false
	if opt := msg.IsEdns0(); opt != nil {
		do = opt.Do()
	}
	return fmt.Sprintf("%s|%d|%d|%t|%t", strings.ToLower(q.Name), q.Qtype, q.Qclass, do, msg.CheckingDisabled)
}

// responseTTL returns the cache lifetime for a DNS response. Errors other
// than NXDOMAIN and empty responses are not cached (ttl = 0).
func responseTTL(rawResp []byte) time.Duration {
	var msg miekgdns.Msg
	if err := msg.Unpack(rawResp); err != nil {
		return 0
	}
	switch msg.Rcode {
	case miekgdns.RcodeSuccess, miekgdns.RcodeNameError:
	default:
		return 0
	}
	ttl := uint32(^uint32(0))
	found := false
	for _, rr := range msg.Answer {
		if h := rr.Header(); h != nil {
			if h.Ttl < ttl {
				ttl = h.Ttl
			}
			found = true
		}
	}
	if !found || msg.Rcode == miekgdns.RcodeNameError {
		return cacheDefaultTTL
	}
	d := time.Duration(ttl) * time.Second
	if d < cacheMinTTL {
		d = cacheMinTTL
	}
	if d > cacheMaxTTL {
		d = cacheMaxTTL
	}
	return d
}

// CNAMEChain returns the CNAME targets in a DNS response, in answer order.
func CNAMEChain(rawResp []byte) []string {
	var msg miekgdns.Msg
	if err := msg.Unpack(rawResp); err != nil {
		return nil
	}
	var targets []string
	for _, rr := range msg.Answer {
		if c, ok := rr.(*miekgdns.CNAME); ok {
			targets = append(targets, strings.TrimSuffix(c.Target, "."))
		}
	}
	return targets
}

type dnsCacheEntry struct {
	resp    []byte
	expires time.Time
}

type dnsResponseCache struct {
	mu      sync.Mutex
	entries map[string]dnsCacheEntry
}

func (c *dnsResponseCache) get(key string) ([]byte, bool) {
	if key == "" {
		return nil, false
	}
	c.mu.Lock()
	defer c.mu.Unlock()
	e, ok := c.entries[key]
	if !ok {
		return nil, false
	}
	if time.Now().After(e.expires) {
		delete(c.entries, key)
		return nil, false
	}
	out := make([]byte, len(e.resp))
	copy(out, e.resp)
	return out, true
}

func (c *dnsResponseCache) put(key string, resp []byte, ttl time.Duration) {
	if key == "" || ttl <= 0 {
		return
	}
	c.mu.Lock()
	defer c.mu.Unlock()
	if c.entries == nil {
		c.entries = make(map[string]dnsCacheEntry)
	}
	if len(c.entries) >= 512 {
		now := time.Now()
		for k, e := range c.entries {
			if now.After(e.expires) {
				delete(c.entries, k)
			}
		}
		if len(c.entries) >= 512 {
			c.entries = make(map[string]dnsCacheEntry)
		}
	}
	cp := make([]byte, len(resp))
	copy(cp, resp)
	c.entries[key] = dnsCacheEntry{resp: cp, expires: time.Now().Add(ttl)}
}

func (c *dnsResponseCache) clear() {
	c.mu.Lock()
	c.entries = make(map[string]dnsCacheEntry)
	c.mu.Unlock()
}
