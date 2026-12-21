package dns

import (
	"net"
	"strings"
	"testing"
	"time"

	miekgdns "github.com/miekg/dns"
)

// maxQName returns a valid FQDN near the 255-octet wire limit. upper selects
// uppercase letters so both branches of the case flipper are exercised.
func maxQName(upper bool) string {
	labels := []string{
		strings.Repeat("a", 63),
		strings.Repeat("b", 63),
		strings.Repeat("c", 63),
		strings.Repeat("d", 61),
	}
	name := strings.Join(labels, ".") + "."
	if upper {
		name = strings.ToUpper(name)
	}
	return name
}

func TestRandomizeQNameCaseLongName(t *testing.T) {
	for _, upper := range []bool{false, true} {
		name := maxQName(upper)
		got, ok := randomizeQNameCase(name)
		if !ok {
			t.Fatalf("randomizeQNameCase rejected valid long name (len=%d)", len(name))
		}
		if len(got) != len(name) {
			t.Fatalf("length changed: got %d, want %d", len(got), len(name))
		}
		if !strings.EqualFold(got, name) {
			t.Fatalf("case randomization changed letters: got %q, want %q", got, name)
		}
	}
}

func TestPrepareQueryLongNameRoundTrip(t *testing.T) {
	for _, upper := range []bool{false, true} {
		name := maxQName(upper)
		raw := query(t, name, miekgdns.TypeA)

		prepared, mask, err := prepareQuery(raw)
		if err != nil {
			t.Fatalf("prepareQuery failed: %v", err)
		}
		if mask == nil || !mask.changed {
			t.Fatal("expected prepareQuery to change the query")
		}

		req := unpack(t, prepared)
		if len(req.Question) != 1 {
			t.Fatalf("expected 1 question, got %d", len(req.Question))
		}
		if !strings.EqualFold(req.Question[0].Name, name) {
			t.Fatalf("question name changed: got %q, want %q", req.Question[0].Name, name)
		}

		reply := new(miekgdns.Msg)
		reply.SetReply(req)
		rr, err := miekgdns.NewRR(req.Question[0].Name + " 60 IN A 192.0.2.1")
		if err != nil {
			t.Fatalf("build answer: %v", err)
		}
		reply.Answer = append(reply.Answer, rr)
		replyRaw, err := reply.Pack()
		if err != nil {
			t.Fatalf("pack reply: %v", err)
		}

		restored := restoreResponse(replyRaw, mask)
		resp := unpack(t, restored)
		if resp.Id != mask.originalID {
			t.Fatalf("transaction ID not restored: got %d, want %d", resp.Id, mask.originalID)
		}
		if len(resp.Question) != 1 || resp.Question[0].Name != name {
			t.Fatalf("question name not restored: got %q, want %q", resp.Question[0].Name, name)
		}
		if len(resp.Answer) != 1 || resp.Answer[0].Header().Name != name {
			t.Fatalf("answer owner name not restored: got %q, want %q", resp.Answer[0].Header().Name, name)
		}
	}
}

func TestRandomizeQNameCase(t *testing.T) {
	if _, ok := randomizeQNameCase(""); ok {
		t.Fatal("empty name should be rejected")
	}
	if _, ok := randomizeQNameCase("a\\.b.example.com."); ok {
		t.Fatal("escaped name should be rejected")
	}

	name := "www.example.com."
	seenMixed := false
	for i := 0; i < 64; i++ {
		got, ok := randomizeQNameCase(name)
		if !ok {
			t.Fatal("randomizeQNameCase rejected a valid name")
		}
		if len(got) != len(name) {
			t.Fatalf("length changed: got %d, want %d", len(got), len(name))
		}
		if !strings.EqualFold(got, name) {
			t.Fatalf("case randomization changed letters: got %q, want %q", got, name)
		}
		if strings.IndexFunc(got, func(r rune) bool {
			return r >= 'A' && r <= 'Z'
		}) >= 0 && got != strings.ToUpper(name) {
			seenMixed = true
		}
	}
	if !seenMixed {
		t.Fatal("expected at least one mixed-case qname across 64 attempts")
	}

	mixed, ok := randomizeQNameCase("MiXeD.Example.COM.")
	if !ok || !strings.EqualFold(mixed, "MiXeD.Example.COM.") {
		t.Fatalf("unexpected result for mixed-case name: %q, %v", mixed, ok)
	}
}

func TestPrepareQueryMasksIdentityAndStripsECS(t *testing.T) {
	origName := "www.Example.COM."
	m := new(miekgdns.Msg)
	m.SetQuestion(origName, miekgdns.TypeA)
	m.Id = 0x1234
	m.SetEdns0(1232, false)
	opt := m.IsEdns0()
	opt.Option = append(opt.Option,
		&miekgdns.EDNS0_SUBNET{
			Code:          miekgdns.EDNS0SUBNET,
			Family:        1,
			SourceNetmask: 24,
			Address:       net.ParseIP("203.0.113.0"),
		},
		&miekgdns.EDNS0_NSID{Code: miekgdns.EDNS0NSID, Nsid: "abcd"},
	)
	raw, err := m.Pack()
	if err != nil {
		t.Fatalf("pack query: %v", err)
	}

	ids := make(map[uint16]struct{})
	seenDifferentCase := false
	for i := 0; i < 32; i++ {
		prepared, mask, err := prepareQuery(raw)
		if err != nil {
			t.Fatalf("prepareQuery failed: %v", err)
		}
		if mask == nil || !mask.changed || !mask.questionSet {
			t.Fatalf("unexpected mask: %+v", mask)
		}
		if mask.originalID != 0x1234 || mask.originalQ != origName {
			t.Fatalf("mask did not record original query: %+v", mask)
		}
		ids[mask.originalID] = struct{}{}

		req := unpack(t, prepared)
		if req.Question[0].Name == origName {
			t.Logf("attempt %d kept original qname case", i)
		} else {
			seenDifferentCase = true
		}
		if !strings.EqualFold(req.Question[0].Name, origName) {
			t.Fatalf("qname letters changed: got %q, want %q", req.Question[0].Name, origName)
		}
		ids[req.Id] = struct{}{}

		qopt := req.IsEdns0()
		if qopt == nil {
			t.Fatal("prepared query has no EDNS0 record")
		}
		var nsid, padding bool
		for _, o := range qopt.Option {
			switch o.(type) {
			case *miekgdns.EDNS0_SUBNET:
				t.Fatal("ECS option was not stripped")
			case *miekgdns.EDNS0_NSID:
				nsid = true
			case *miekgdns.EDNS0_PADDING:
				padding = true
			}
		}
		if !nsid {
			t.Fatal("non-ECS EDNS option was dropped")
		}
		if !padding {
			t.Fatal("prepared query has no EDNS padding option")
		}
		if len(prepared)%privacyPadBlock != 0 {
			t.Fatalf("prepared query length %d is not a multiple of %d", len(prepared), privacyPadBlock)
		}
	}
	if len(ids) < 2 {
		t.Fatal("transaction ID or qname case did not vary across 32 attempts")
	}
	if !seenDifferentCase {
		t.Fatal("0x20 case randomization did not change any attempt")
	}
}

func TestPrepareQueryAddsEdnsPaddingWhenAbsent(t *testing.T) {
	raw := query(t, "example.com", miekgdns.TypeAAAA)
	prepared, _, err := prepareQuery(raw)
	if err != nil {
		t.Fatalf("prepareQuery failed: %v", err)
	}
	req := unpack(t, prepared)
	opt := req.IsEdns0()
	if opt == nil {
		t.Fatal("expected EDNS0 record to be added")
	}
	hasPadding := false
	for _, o := range opt.Option {
		if _, ok := o.(*miekgdns.EDNS0_PADDING); ok {
			hasPadding = true
		}
	}
	if !hasPadding {
		t.Fatal("expected EDNS0 padding option")
	}
	if len(prepared)%privacyPadBlock != 0 {
		t.Fatalf("prepared query length %d is not a multiple of %d", len(prepared), privacyPadBlock)
	}
}

func TestRestoreResponseIDQuestionAndCNAME(t *testing.T) {
	origName := "www.example.com."
	raw := query(t, origName, miekgdns.TypeA)
	prepared, mask, err := prepareQuery(raw)
	if err != nil {
		t.Fatalf("prepareQuery failed: %v", err)
	}
	req := unpack(t, prepared)

	reply := new(miekgdns.Msg)
	reply.SetReply(req)
	reply.Answer = append(reply.Answer,
		&miekgdns.CNAME{
			Hdr:    miekgdns.RR_Header{Name: req.Question[0].Name, Rrtype: miekgdns.TypeCNAME, Class: miekgdns.ClassINET, Ttl: 60},
			Target: mask.maskedQ,
		},
	)
	replyRaw, err := reply.Pack()
	if err != nil {
		t.Fatalf("pack reply: %v", err)
	}

	restored := restoreResponse(replyRaw, mask)
	resp := unpack(t, restored)
	if resp.Id != mask.originalID {
		t.Fatalf("transaction ID not restored: got %d, want %d", resp.Id, mask.originalID)
	}
	if len(resp.Question) != 1 || resp.Question[0].Name != origName {
		t.Fatalf("question name not restored: got %q, want %q", resp.Question[0].Name, origName)
	}
	if len(resp.Answer) != 1 {
		t.Fatalf("expected 1 answer, got %d", len(resp.Answer))
	}
	cname, ok := resp.Answer[0].(*miekgdns.CNAME)
	if !ok {
		t.Fatalf("expected CNAME answer, got %T", resp.Answer[0])
	}
	if cname.Hdr.Name != origName {
		t.Fatalf("answer owner not restored: got %q, want %q", cname.Hdr.Name, origName)
	}
	if cname.Target != origName {
		t.Fatalf("CNAME target not restored: got %q, want %q", cname.Target, origName)
	}

	if got := restoreResponse(replyRaw, nil); string(got) != string(replyRaw) {
		t.Fatal("nil mask should return response unchanged")
	}
	if got := restoreResponse(replyRaw, &queryMask{}); string(got) != string(replyRaw) {
		t.Fatal("unchanged mask should return response unchanged")
	}
}

func TestCacheKey(t *testing.T) {
	a := query(t, "Example.COM", miekgdns.TypeA)
	b := query(t, "example.com", miekgdns.TypeA)
	if cacheKey(a) == "" || cacheKey(a) != cacheKey(b) {
		t.Fatalf("cache keys should match case-insensitively: %q vs %q", cacheKey(a), cacheKey(b))
	}
	if cacheKey(a) == cacheKey(query(t, "example.com", miekgdns.TypeAAAA)) {
		t.Fatal("cache key should include qtype")
	}
	if cacheKey(a) == cacheKey(query(t, "other.example.com", miekgdns.TypeA)) {
		t.Fatal("cache key should include qname")
	}

	doMsg := new(miekgdns.Msg)
	doMsg.SetQuestion("example.com.", miekgdns.TypeA)
	doMsg.SetEdns0(1232, true)
	doRaw, err := doMsg.Pack()
	if err != nil {
		t.Fatal(err)
	}
	if cacheKey(a) == cacheKey(doRaw) {
		t.Fatal("cache key should include the DO bit")
	}

	cdMsg := new(miekgdns.Msg)
	cdMsg.SetQuestion("example.com.", miekgdns.TypeA)
	cdMsg.CheckingDisabled = true
	cdRaw, err := cdMsg.Pack()
	if err != nil {
		t.Fatal(err)
	}
	if cacheKey(a) == cacheKey(cdRaw) {
		t.Fatal("cache key should include checking-disabled")
	}

	if cacheKey([]byte{1, 2, 3}) != "" {
		t.Fatal("malformed query should have an empty cache key")
	}
	if cacheKey([]byte{0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0}) != "" {
		t.Fatal("query without questions should have an empty cache key")
	}
}

func TestResponseTTL(t *testing.T) {
	req := unpack(t, query(t, "example.com", miekgdns.TypeA))

	build := func(rcode int, ttl uint32, answer bool) []byte {
		m := new(miekgdns.Msg)
		m.SetReply(req)
		m.Rcode = rcode
		if answer {
			rr, err := miekgdns.NewRR("example.com. " + itoa(ttl) + " IN A 192.0.2.1")
			if err != nil {
				t.Fatal(err)
			}
			m.Answer = append(m.Answer, rr)
		}
		raw, err := m.Pack()
		if err != nil {
			t.Fatal(err)
		}
		return raw
	}

	if got := responseTTL(build(miekgdns.RcodeSuccess, 5, true)); got != cacheMinTTL {
		t.Fatalf("low TTL: got %v, want %v", got, cacheMinTTL)
	}
	if got := responseTTL(build(miekgdns.RcodeSuccess, 120, true)); got != 120*time.Second {
		t.Fatalf("normal TTL: got %v, want 120s", got)
	}
	if got := responseTTL(build(miekgdns.RcodeSuccess, 999999, true)); got != cacheMaxTTL {
		t.Fatalf("high TTL: got %v, want %v", got, cacheMaxTTL)
	}
	if got := responseTTL(build(miekgdns.RcodeNameError, 0, false)); got != cacheDefaultTTL {
		t.Fatalf("NXDOMAIN TTL: got %v, want %v", got, cacheDefaultTTL)
	}
	if got := responseTTL(build(miekgdns.RcodeSuccess, 0, false)); got != cacheDefaultTTL {
		t.Fatalf("empty NOERROR TTL: got %v, want %v", got, cacheDefaultTTL)
	}
	if got := responseTTL(build(miekgdns.RcodeServerFailure, 0, false)); got != 0 {
		t.Fatalf("SERVFAIL TTL: got %v, want 0", got)
	}
	if got := responseTTL([]byte{1, 2, 3}); got != 0 {
		t.Fatalf("malformed response TTL: got %v, want 0", got)
	}
}

func itoa(v uint32) string {
	if v == 0 {
		return "0"
	}
	var b [10]byte
	i := len(b)
	for v > 0 {
		i--
		b[i] = byte('0' + v%10)
		v /= 10
	}
	return string(b[i:])
}

func TestDNSCache(t *testing.T) {
	var c dnsResponseCache
	if _, ok := c.get(""); ok {
		t.Fatal("empty key should never hit")
	}
	c.put("", []byte("x"), time.Minute)
	if len(c.entries) != 0 {
		t.Fatal("empty key should not be stored")
	}

	resp := []byte("response")
	c.put("k", resp, time.Minute)
	got, ok := c.get("k")
	if !ok || string(got) != "response" {
		t.Fatalf("expected cache hit, got %q, %v", got, ok)
	}
	got[0] = 'X'
	again, ok := c.get("k")
	if !ok || string(again) != "response" {
		t.Fatalf("cache entry was mutated through returned slice: %q", again)
	}

	c.put("zero", resp, 0)
	if _, ok := c.get("zero"); ok {
		t.Fatal("zero TTL should not be cached")
	}

	c.put("short", resp, time.Millisecond)
	time.Sleep(5 * time.Millisecond)
	if _, ok := c.get("short"); ok {
		t.Fatal("expired entry should miss")
	}

	c.clear()
	if _, ok := c.get("k"); ok {
		t.Fatal("clear should remove entries")
	}
}

func TestCNAMEChain(t *testing.T) {
	req := unpack(t, query(t, "a.example.com", miekgdns.TypeA))
	m := new(miekgdns.Msg)
	m.SetReply(req)
	for _, rrStr := range []string{
		"a.example.com. 60 IN CNAME b.example.com.",
		"b.example.com. 60 IN CNAME c.example.com.",
		"c.example.com. 60 IN A 192.0.2.1",
	} {
		rr, err := miekgdns.NewRR(rrStr)
		if err != nil {
			t.Fatal(err)
		}
		m.Answer = append(m.Answer, rr)
	}
	raw, err := m.Pack()
	if err != nil {
		t.Fatal(err)
	}
	got := CNAMEChain(raw)
	want := []string{"b.example.com", "c.example.com"}
	if len(got) != len(want) {
		t.Fatalf("CNAMEChain = %v, want %v", got, want)
	}
	for i := range want {
		if got[i] != want[i] {
			t.Fatalf("CNAMEChain[%d] = %q, want %q", i, got[i], want[i])
		}
	}

	noCNAME := new(miekgdns.Msg)
	noCNAME.SetReply(req)
	rr, err := miekgdns.NewRR("a.example.com. 60 IN A 192.0.2.1")
	if err != nil {
		t.Fatal(err)
	}
	noCNAME.Answer = append(noCNAME.Answer, rr)
	noRaw, err := noCNAME.Pack()
	if err != nil {
		t.Fatal(err)
	}
	if got := CNAMEChain(noRaw); len(got) != 0 {
		t.Fatalf("expected no CNAME targets, got %v", got)
	}
	if got := CNAMEChain([]byte{1, 2, 3}); len(got) != 0 {
		t.Fatalf("malformed response should return nil, got %v", got)
	}
}
