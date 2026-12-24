package tunnel

import (
	"net"
	"strings"
	"testing"

	"github.com/miekg/dns"
)

// replyWithPadding mimics a DoH upstream that answers with EDNS padding.
func replyWithPadding(padding int) func(*dns.Msg) *dns.Msg {
	return func(r *dns.Msg) *dns.Msg {
		m := new(dns.Msg)
		m.SetReply(r)
		for _, ip := range []string{"192.0.2.1", "192.0.2.2"} {
			rr, err := dns.NewRR(r.Question[0].Name + " 300 IN A " + ip)
			if err == nil {
				m.Answer = append(m.Answer, rr)
			}
		}
		opt := &dns.OPT{Hdr: dns.RR_Header{Name: ".", Rrtype: dns.TypeOPT, Class: 1232}}
		opt.Option = append(opt.Option, &dns.EDNS0_PADDING{Padding: make([]byte, padding)})
		m.Extra = append(m.Extra, opt)
		return m
	}
}

func TestServeDNSStripsUpstreamPaddingForPlainUDPClient(t *testing.T) {
	up := startUpstream(t, replyWithPadding(400))
	e, _ := newServeEngine(t, up.addr)
	w := &fakeWriter{remote: udpClient(5555)}
	e.ServeDNS(w, msgFor("new6.skymovieshd.clinic", dns.TypeA))

	if w.writes != 1 || w.msg == nil {
		t.Fatalf("writes = %d, msg = %v", w.writes, w.msg)
	}
	if opt := w.msg.IsEdns0(); opt != nil {
		t.Fatalf("plain client got OPT reply: %v", opt)
	}
	packed, err := w.msg.Pack()
	if err != nil {
		t.Fatalf("pack reply: %v", err)
	}
	if len(packed) > dns.MinMsgSize {
		t.Fatalf("plain UDP reply is %d bytes, want <= %d", len(packed), dns.MinMsgSize)
	}
	if len(w.msg.Answer) != 2 {
		t.Fatalf("answers = %d, want 2", len(w.msg.Answer))
	}
}

func TestServeDNSKeepsClientEdnsButRemovesPadding(t *testing.T) {
	up := startUpstream(t, replyWithPadding(400))
	e, _ := newServeEngine(t, up.addr)
	req := msgFor("new6.skymovieshd.clinic", dns.TypeA)
	req.SetEdns0(1232, false)
	w := &fakeWriter{remote: udpClient(5555)}
	e.ServeDNS(w, req)

	opt := w.msg.IsEdns0()
	if opt == nil {
		t.Fatal("EDNS client lost its OPT reply")
	}
	for _, o := range opt.Option {
		if _, padding := o.(*dns.EDNS0_PADDING); padding {
			t.Fatal("upstream padding leaked to EDNS client")
		}
	}
}

type tcpFakeWriter struct{ *fakeWriter }

func (w *tcpFakeWriter) LocalAddr() net.Addr {
	return &net.TCPAddr{IP: net.IPv4(127, 0, 0, 1), Port: 53}
}

func TestWriteStandaloneReplyTruncatesLargeUDPResponse(t *testing.T) {
	req := msgFor("big.example", dns.TypeTXT)
	reply := new(dns.Msg)
	reply.SetReply(req)
	for i := 0; i < 20; i++ {
		rr, err := dns.NewRR(req.Question[0].Name + ` 60 IN TXT "` + strings.Repeat("x", 40) + `"`)
		if err != nil {
			t.Fatal(err)
		}
		reply.Answer = append(reply.Answer, rr)
	}

	udp := &fakeWriter{remote: udpClient(1)}
	writeStandaloneReply(udp, req, reply.Copy())
	packed, err := udp.msg.Pack()
	if err != nil {
		t.Fatal(err)
	}
	if len(packed) > dns.MinMsgSize || !udp.msg.Truncated {
		t.Fatalf("UDP reply len=%d truncated=%v, want <=%d and TC set", len(packed), udp.msg.Truncated, dns.MinMsgSize)
	}

	tcp := &tcpFakeWriter{&fakeWriter{remote: udpClient(1)}}
	writeStandaloneReply(tcp, req, reply.Copy())
	if tcp.msg.Truncated || len(tcp.msg.Answer) != 20 {
		t.Fatalf("TCP reply truncated=%v answers=%d, want full response", tcp.msg.Truncated, len(tcp.msg.Answer))
	}
}
