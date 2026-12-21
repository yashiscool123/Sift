package tunnel

import "testing"

func TestIsLocalDiscoveryPort(t *testing.T) {
	for _, port := range []int{137, 1900, 5353, 5355} {
		if !isLocalDiscoveryPort(port) {
			t.Fatalf("port %d should be treated as local discovery", port)
		}
	}
	for _, port := range []int{53, 80, 443, 853, 5354, 5352, 0, -1} {
		if isLocalDiscoveryPort(port) {
			t.Fatalf("port %d should not be treated as local discovery", port)
		}
	}
}

func TestIsLocalDiscoveryPacket(t *testing.T) {
	ipv4UDP := func(destPort uint16) []byte {
		pkt := make([]byte, ipv4HeaderSize+udpHeaderSize)
		pkt[0] = 0x45
		pkt[9] = 17
		pkt[ipv4HeaderSize+2] = byte(destPort >> 8)
		pkt[ipv4HeaderSize+3] = byte(destPort)
		return pkt
	}
	ipv6UDP := func(destPort uint16) []byte {
		pkt := make([]byte, ipv6HeaderSize+udpHeaderSize)
		pkt[0] = 0x60
		pkt[6] = 17
		pkt[ipv6HeaderSize+2] = byte(destPort >> 8)
		pkt[ipv6HeaderSize+3] = byte(destPort)
		return pkt
	}

	for _, port := range []uint16{137, 1900, 5353, 5355} {
		if p := ipv4UDP(port); !isLocalDiscoveryPacket(p, len(p)) {
			t.Fatalf("IPv4 UDP %d should be a discovery packet", port)
		}
		if p := ipv6UDP(port); !isLocalDiscoveryPacket(p, len(p)) {
			t.Fatalf("IPv6 UDP %d should be a discovery packet", port)
		}
	}
	if p := ipv4UDP(53); isLocalDiscoveryPacket(p, len(p)) {
		t.Fatal("IPv4 UDP 53 should not be a discovery packet")
	}
	if p := ipv4UDP(5353); isLocalDiscoveryPacket(p, len(p)) {
		p[9] = 6 // TCP
		if isLocalDiscoveryPacket(p, len(p)) {
			t.Fatal("TCP packets should not match the UDP discovery check")
		}
	}
	if isLocalDiscoveryPacket([]byte{1, 2, 3}, 3) {
		t.Fatal("short packet should not match")
	}
}

func TestEngineBlockLocalDiscoveryToggle(t *testing.T) {
	e := NewEngine()
	if e.IsBlockLocalDiscovery() {
		t.Fatal("local discovery blocking should be off by default")
	}
	e.SetBlockLocalDiscovery(true)
	if !e.IsBlockLocalDiscovery() {
		t.Fatal("expected local discovery blocking to be on")
	}
	e.SetBlockLocalDiscovery(false)
	if e.IsBlockLocalDiscovery() {
		t.Fatal("expected local discovery blocking to be off")
	}
}
