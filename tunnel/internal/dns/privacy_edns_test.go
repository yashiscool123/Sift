package dns

import (
	"testing"

	miekgdns "github.com/miekg/dns"
)

func paddedUpstreamReply(t *testing.T, req *miekgdns.Msg) []byte {
	t.Helper()
	reply := new(miekgdns.Msg)
	reply.SetReply(req)
	rr, err := miekgdns.NewRR(req.Question[0].Name + " 300 IN A 192.0.2.1")
	if err != nil {
		t.Fatal(err)
	}
	reply.Answer = append(reply.Answer, rr)
	opt := &miekgdns.OPT{Hdr: miekgdns.RR_Header{Name: ".", Rrtype: miekgdns.TypeOPT, Class: 1232}}
	opt.Option = append(opt.Option, &miekgdns.EDNS0_PADDING{Padding: make([]byte, 400)})
	reply.Extra = append(reply.Extra, opt)
	raw, err := reply.Pack()
	if err != nil {
		t.Fatal(err)
	}
	return raw
}

func TestRestoreResponseStripsEdnsForPlainQuery(t *testing.T) {
	raw := query(t, "new6.skymovieshd.clinic", miekgdns.TypeA)
	prepared, mask, err := prepareQuery(raw)
	if err != nil {
		t.Fatal(err)
	}
	restored := restoreResponse(paddedUpstreamReply(t, unpack(t, prepared)), mask)
	resp := unpack(t, restored)
	if resp.IsEdns0() != nil {
		t.Fatal("plain query response must not contain OPT")
	}
	if len(restored) > miekgdns.MinMsgSize {
		t.Fatalf("plain response is %d bytes, want <= %d", len(restored), miekgdns.MinMsgSize)
	}
	if len(resp.Answer) != 1 {
		t.Fatalf("answers = %d, want 1", len(resp.Answer))
	}
}

func TestRestoreResponseKeepsClientEdnsWithoutPadding(t *testing.T) {
	req := new(miekgdns.Msg)
	req.SetQuestion("new6.skymovieshd.clinic.", miekgdns.TypeA)
	req.SetEdns0(1232, false)
	raw, err := req.Pack()
	if err != nil {
		t.Fatal(err)
	}
	prepared, mask, err := prepareQuery(raw)
	if err != nil {
		t.Fatal(err)
	}
	restored := restoreResponse(paddedUpstreamReply(t, unpack(t, prepared)), mask)
	resp := unpack(t, restored)
	opt := resp.IsEdns0()
	if opt == nil {
		t.Fatal("EDNS query response lost OPT")
	}
	for _, o := range opt.Option {
		if _, padding := o.(*miekgdns.EDNS0_PADDING); padding {
			t.Fatal("upstream padding leaked to client")
		}
	}
}
