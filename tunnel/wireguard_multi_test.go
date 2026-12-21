package tunnel

import (
	"encoding/base64"
	"encoding/binary"
	"encoding/json"
	"net"
	"net/netip"
	"testing"
)

func wgConfigJSONForTest(t *testing.T, c WgConfig) string {
	t.Helper()
	b, err := json.Marshal(c)
	if err != nil {
		t.Fatal(err)
	}
	return string(b)
}

func marshalTunnelsForTest(t *testing.T, entries []WgTunnelEntry) string {
	t.Helper()
	b, err := json.Marshal(entries)
	if err != nil {
		t.Fatal(err)
	}
	return string(b)
}

func testWgEntry(id, ifaceAddr string, allowedIPs ...string) WgTunnelEntry {
	key := base64.StdEncoding.EncodeToString(make([]byte, 32))
	return WgTunnelEntry{
		ID:   id,
		Name: id,
		Config: WgConfig{
			Interface: WgInterface{PrivateKey: key, Address: []string{ifaceAddr}},
			Peers: []WgPeer{{
				PublicKey:  key,
				Endpoint:   func() *string { ep := "203.0.113.5:51820"; return &ep }(),
				AllowedIPs: allowedIPs,
			}},
		},
	}
}

func TestParseWgTunnelsJSON(t *testing.T) {
	single := testWgEntry("one", "10.8.0.2/32", "0.0.0.0/0")
	jsonSingle := wgConfigJSONForTest(t, single.Config)
	entries, err := ParseWgTunnelsJSON(jsonSingle)
	if err != nil || len(entries) != 1 || entries[0].ID != "default" {
		t.Fatalf("single parse = %+v, err=%v", entries, err)
	}

	multi := []WgTunnelEntry{
		testWgEntry("work", "10.8.0.2/32", "10.20.0.0/16"),
		testWgEntry("media", "10.9.0.2/32", "0.0.0.0/0"),
	}
	entries, err = ParseWgTunnelsJSON(marshalTunnelsForTest(t, multi))
	if err != nil || len(entries) != 2 {
		t.Fatalf("multi parse = %+v, err=%v", entries, err)
	}
	if entries[0].ID != "work" || entries[1].ID != "media" {
		t.Fatalf("ids = %q, %q", entries[0].ID, entries[1].ID)
	}
}

func TestSelectWgTunnelLongestPrefix(t *testing.T) {
	plans, err := buildWgTunnelPlans([]WgTunnelEntry{
		testWgEntry("default", "10.8.0.2/32", "0.0.0.0/0"),
		testWgEntry("work", "10.9.0.2/32", "10.20.0.0/16"),
	})
	if err != nil {
		t.Fatal(err)
	}
	if idx, plan := selectWgTunnel(plans, netip.MustParseAddr("10.20.1.5")); idx != 1 || plan.entry.ID != "work" {
		t.Fatalf("10.20.1.5 routed to %v (%v), want work", idx, plan)
	}
	if idx, plan := selectWgTunnel(plans, netip.MustParseAddr("1.1.1.1")); idx != 0 || plan.entry.ID != "default" {
		t.Fatalf("1.1.1.1 routed to %v, want default", idx)
	}
	if idx, plan := selectWgTunnel(plans, netip.MustParseAddr("2001:db8::1")); idx != -1 || plan != nil {
		t.Fatalf("IPv6 routed to %v, want none", idx)
	}
}

func buildIPv4TCPPacket(src, dst net.IP, srcPort, dstPort uint16) []byte {
	pkt := make([]byte, 40)
	pkt[0] = 0x45
	binary.BigEndian.PutUint16(pkt[2:4], uint16(len(pkt)))
	pkt[8] = 64
	pkt[9] = ProtocolTCP
	copy(pkt[12:16], src.To4())
	copy(pkt[16:20], dst.To4())
	binary.BigEndian.PutUint16(pkt[20:22], srcPort)
	binary.BigEndian.PutUint16(pkt[22:24], dstPort)
	pkt[32] = 0x50 // data offset 5
	recomputePacketChecksums(pkt, 4, 20, ProtocolTCP)
	return pkt
}

func buildWgTestIPv4UDPPacket(src, dst net.IP, srcPort, dstPort uint16, payload []byte) []byte {
	pkt := make([]byte, 20+8+len(payload))
	pkt[0] = 0x45
	binary.BigEndian.PutUint16(pkt[2:4], uint16(len(pkt)))
	pkt[8] = 64
	pkt[9] = ProtocolUDP
	copy(pkt[12:16], src.To4())
	copy(pkt[16:20], dst.To4())
	binary.BigEndian.PutUint16(pkt[20:22], srcPort)
	binary.BigEndian.PutUint16(pkt[22:24], dstPort)
	binary.BigEndian.PutUint16(pkt[24:26], uint16(8+len(payload)))
	copy(pkt[28:], payload)
	sum := sumWords(pkt[12:20])
	sum += uint32(ProtocolUDP)
	sum += uint32(8 + len(payload))
	sum += sumWords(pkt[20:])
	checksum := checksumFold(sum)
	if checksum == 0 {
		checksum = 0xffff
	}
	binary.BigEndian.PutUint16(pkt[26:28], checksum)
	return pkt
}

func validIPv4UDPChecksum(pkt []byte) bool {
	if len(pkt) < 28 || pkt[9] != ProtocolUDP {
		return false
	}
	sum := sumWords(pkt[12:20])
	sum += uint32(ProtocolUDP)
	sum += uint32(len(pkt) - 20)
	sum += sumWords(pkt[20:])
	return checksumFold(sum) == 0
}

func TestWgMultiTunnelUdpNatKeepsPayloadAndChecksum(t *testing.T) {
	plans, err := buildWgTunnelPlans([]WgTunnelEntry{
		testWgEntry("work", "10.8.0.2/32", "10.20.0.0/16"),
	})
	if err != nil {
		t.Fatal(err)
	}
	plan := plans[0]
	nat := newWgNatTable()
	payload := []byte("udp nat payload")
	pkt := buildWgTestIPv4UDPPacket(net.ParseIP("100.64.100.2"), net.ParseIP("10.20.1.5"), 40000, 5353, payload)
	if !validIPv4UDPChecksum(pkt) {
		t.Fatal("test packet had an invalid initial UDP checksum")
	}
	if !rewriteWgOutbound(pkt, plan, nat) {
		t.Fatal("outbound UDP packet was not NATed")
	}
	if got := net.IP(pkt[12:16]).String(); got != "10.8.0.2" {
		t.Fatalf("outbound source = %s, want 10.8.0.2", got)
	}
	if got := pkt[28:]; string(got) != string(payload) {
		t.Fatalf("outbound payload = %q, want %q", got, payload)
	}
	if !validIPv4UDPChecksum(pkt) {
		t.Fatal("outbound UDP checksum invalid after NAT")
	}

	replyPayload := []byte("udp nat reply")
	reply := buildWgTestIPv4UDPPacket(net.ParseIP("10.20.1.5"), net.ParseIP("10.8.0.2"), 5353, 40000, replyPayload)
	if !rewriteWgInbound(reply, plan, nat) {
		t.Fatal("inbound UDP packet was not reverse NATed")
	}
	if got := net.IP(reply[16:20]).String(); got != "100.64.100.2" {
		t.Fatalf("inbound destination = %s, want 100.64.100.2", got)
	}
	if got := reply[28:]; string(got) != string(replyPayload) {
		t.Fatalf("inbound payload = %q, want %q", got, replyPayload)
	}
	if !validIPv4UDPChecksum(reply) {
		t.Fatal("inbound UDP checksum invalid after reverse NAT")
	}
}

func TestWgMultiTunnelSourceNATRoundTrip(t *testing.T) {
	plans, err := buildWgTunnelPlans([]WgTunnelEntry{
		testWgEntry("work", "10.8.0.2/32", "10.20.0.0/16"),
	})
	if err != nil {
		t.Fatal(err)
	}
	plan := plans[0]
	nat := newWgNatTable()
	appIP := net.ParseIP("100.64.100.2")
	remoteIP := net.ParseIP("10.20.1.5")
	pkt := buildIPv4TCPPacket(appIP, remoteIP, 40000, 443)
	if !rewriteWgOutbound(pkt, plan, nat) {
		t.Fatal("outbound packet was not NATed")
	}
	if got := net.IP(pkt[12:16]).String(); got != "10.8.0.2" {
		t.Fatalf("outbound source = %s, want 10.8.0.2", got)
	}
	// Return packet from the remote side addressed to the tunnel interface IP.
	reply := buildIPv4TCPPacket(remoteIP, net.ParseIP("10.8.0.2"), 443, 40000)
	if !rewriteWgInbound(reply, plan, nat) {
		t.Fatal("inbound packet was not reverse NATed")
	}
	if got := net.IP(reply[16:20]).String(); got != "100.64.100.2" {
		t.Fatalf("inbound destination = %s, want 100.64.100.2", got)
	}
}

func TestMultiWgOutboundTunnelForIP(t *testing.T) {
	multi, err := newMultiWgOutbound([]WgTunnelEntry{
		testWgEntry("default", "10.8.0.2/32", "0.0.0.0/0"),
		testWgEntry("work", "10.9.0.2/32", "10.20.0.0/16"),
	}, nil, nil)
	if err != nil {
		t.Fatal(err)
	}
	defer multi.Stop()
	if id, ok := multi.tunnelForIP(net.ParseIP("10.20.1.5")); !ok || id != "work" {
		t.Fatalf("tunnelForIP = %q, %v, want work", id, ok)
	}
	if id, ok := multi.tunnelForIP(net.ParseIP("8.8.8.8")); !ok || id != "default" {
		t.Fatalf("tunnelForIP = %q, %v, want default", id, ok)
	}
}
