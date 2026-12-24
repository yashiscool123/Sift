package wireguard

import (
	"encoding/binary"
	"net"
	"testing"
)

func TestUdpDnsForwarderRoundtripAndIntercept(t *testing.T) {
	ch := NewChannelTUN(nil)
	defer ch.Close()

	var captured []byte
	fwd := NewUdpDnsForwarder(net.ParseIP("10.64.0.2"), func(pkt []byte) {
		captured = append([]byte(nil), pkt...)
		// Deliver reply via ChannelTUN.Write to exercise the intercept hook.
		ihl := int(pkt[0]&0x0F) * 4
		srcPort := binary.BigEndian.Uint16(pkt[ihl : ihl+2])
		reply := buildIPv4UDPPacket(net.ParseIP("10.64.0.1"), net.ParseIP("10.64.0.2"), 53, srcPort, []byte("dns-reply"))
		if _, err := ch.Write([][]byte{reply}, 0); err != nil {
			t.Errorf("ChannelTUN.Write failed: %v", err)
		}
	}, ch)

	resp, err := fwd.Query([]byte("dns-query"), "10.64.0.1:53")
	if err != nil {
		t.Fatalf("Query failed: %v", err)
	}
	if string(resp) != "dns-reply" {
		t.Fatalf("got %q, want %q", resp, "dns-reply")
	}
	if len(captured) < 28 || captured[9] != 17 {
		t.Fatalf("captured invalid IPv4 UDP packet: len=%d", len(captured))
	}
	other := buildIPv4UDPPacket(net.ParseIP("1.1.1.1"), net.ParseIP("10.64.0.2"), 443, 55555, []byte("hi"))
	if fwd.HandleInbound(other) {
		t.Fatalf("non-DNS packet was unexpectedly consumed")
	}
}
