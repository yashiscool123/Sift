package wireguard

import (
	"encoding/binary"
	"fmt"
	"net"
	"strconv"
	"sync"
	"sync/atomic"
	"time"
)

// IsInternalTunnelIP reports whether ip is a private, loopback, link-local, or CGNAT (100.64.0.0/10) address
// that typically lives inside a VPN tunnel rather than on the physical internet.
func IsInternalTunnelIP(ip net.IP) bool {
	if ip == nil {
		return false
	}
	if ip.IsPrivate() || ip.IsLoopback() || ip.IsLinkLocalUnicast() {
		return true
	}
	if ip4 := ip.To4(); ip4 != nil {
		return ip4[0] == 100 && ip4[1] >= 64 && ip4[1] <= 127
	}
	return false
}

// UdpDnsForwarder exchanges raw UDP DNS packets directly through an active WireGuard tunnel
// by crafting IPv4/UDP packets into HandlePacket and intercepting matching replies via ChannelTUN.
type UdpDnsForwarder struct {
	localIP net.IP
	sendFn  func([]byte)
	mu      sync.Mutex
	pending map[uint16]chan []byte
	nextID  atomic.Uint32
}

// NewUdpDnsForwarder creates a forwarder bound to the WireGuard interface IPv4 address.
func NewUdpDnsForwarder(localIP net.IP, sendFn func([]byte), chTun *ChannelTUN) *UdpDnsForwarder {
	f := &UdpDnsForwarder{
		localIP: localIP.To4(),
		sendFn:  sendFn,
		pending: make(map[uint16]chan []byte),
	}
	f.nextID.Store(41000)
	if chTun != nil {
		chTun.SetDnsIntercept(f.HandleInbound)
	}
	return f
}

// Query sends rawQuery to dstServer (host or host:port) inside the WireGuard tunnel and awaits the DNS reply.
func (f *UdpDnsForwarder) Query(rawQuery []byte, dstServer string) ([]byte, error) {
	if f == nil || f.localIP == nil || f.sendFn == nil {
		return nil, fmt.Errorf("wireguard DNS forwarder not initialized")
	}
	host := dstServer
	port := 53
	if h, p, err := net.SplitHostPort(dstServer); err == nil {
		host = h
		if pn, pErr := strconv.Atoi(p); pErr == nil && pn > 0 {
			port = pn
		}
	}
	dstIP := net.ParseIP(host).To4()
	if dstIP == nil {
		return nil, fmt.Errorf("wireguard DNS forwarder supports IPv4 server, got %q", dstServer)
	}

	srcPort := f.allocPort()
	if srcPort == 0 {
		return nil, fmt.Errorf("wireguard DNS forwarder: no ephemeral ports free")
	}
	ch := make(chan []byte, 1)
	f.mu.Lock()
	f.pending[srcPort] = ch
	f.mu.Unlock()
	defer func() {
		f.mu.Lock()
		delete(f.pending, srcPort)
		f.mu.Unlock()
	}()

	pkt := buildIPv4UDPPacket(f.localIP, dstIP, srcPort, uint16(port), rawQuery)
	f.sendFn(pkt)

	select {
	case resp := <-ch:
		return resp, nil
	case <-time.After(3500 * time.Millisecond):
		return nil, fmt.Errorf("wireguard DNS query to %s timed out", dstServer)
	}
}

func (f *UdpDnsForwarder) allocPort() uint16 {
	f.mu.Lock()
	defer f.mu.Unlock()
	for i := 0; i < 1000; i++ {
		n := uint16(41000 + (f.nextID.Add(1) % 20000))
		if _, exists := f.pending[n]; !exists {
			return n
		}
	}
	return 0
}

// HandleInbound inspects decrypted packets arriving from wireguard-go and captures matching DNS replies.
func (f *UdpDnsForwarder) HandleInbound(pkt []byte) bool {
	if len(pkt) < 28 || pkt[0]>>4 != 4 || pkt[9] != 17 {
		return false
	}
	ihl := int(pkt[0]&0x0F) * 4
	if ihl < 20 || len(pkt) < ihl+8 {
		return false
	}
	dstIP := net.IP(pkt[16:20])
	if !dstIP.Equal(f.localIP) {
		return false
	}
	dstPort := binary.BigEndian.Uint16(pkt[ihl+2 : ihl+4])
	f.mu.Lock()
	ch, ok := f.pending[dstPort]
	if ok {
		delete(f.pending, dstPort)
	}
	f.mu.Unlock()
	if !ok {
		return false
	}
	udpLen := int(binary.BigEndian.Uint16(pkt[ihl+4 : ihl+6]))
	if udpLen < 8 || ihl+udpLen > len(pkt) {
		return false
	}
	payload := make([]byte, udpLen-8)
	copy(payload, pkt[ihl+8:ihl+udpLen])
	select {
	case ch <- payload:
	default:
	}
	return true
}

func buildIPv4UDPPacket(srcIP, dstIP net.IP, srcPort, dstPort uint16, payload []byte) []byte {
	udpLen := 8 + len(payload)
	totalLen := 20 + udpLen
	pkt := make([]byte, totalLen)
	pkt[0] = 0x45
	binary.BigEndian.PutUint16(pkt[2:4], uint16(totalLen))
	pkt[8] = 64
	pkt[9] = 17
	copy(pkt[12:16], srcIP.To4())
	copy(pkt[16:20], dstIP.To4())
	binary.BigEndian.PutUint16(pkt[10:12], checksum(pkt[:20]))

	binary.BigEndian.PutUint16(pkt[20:22], srcPort)
	binary.BigEndian.PutUint16(pkt[22:24], dstPort)
	binary.BigEndian.PutUint16(pkt[24:26], uint16(udpLen))
	copy(pkt[28:], payload)
	binary.BigEndian.PutUint16(pkt[26:28], udpChecksum(srcIP.To4(), dstIP.To4(), pkt[20:]))
	return pkt
}

func checksum(data []byte) uint16 {
	var sum uint32
	for i := 0; i+1 < len(data); i += 2 {
		sum += uint32(binary.BigEndian.Uint16(data[i : i+2]))
	}
	if len(data)%2 == 1 {
		sum += uint32(data[len(data)-1]) << 8
	}
	for sum > 0xFFFF {
		sum = (sum & 0xFFFF) + (sum >> 16)
	}
	return ^uint16(sum)
}

func udpChecksum(srcIP, dstIP, udpSegment []byte) uint16 {
	var sum uint32
	for i := 0; i < 4; i += 2 {
		sum += uint32(binary.BigEndian.Uint16(srcIP[i : i+2]))
		sum += uint32(binary.BigEndian.Uint16(dstIP[i : i+2]))
	}
	sum += 17
	sum += uint32(len(udpSegment))
	for i := 0; i+1 < len(udpSegment); i += 2 {
		sum += uint32(binary.BigEndian.Uint16(udpSegment[i : i+2]))
	}
	if len(udpSegment)%2 == 1 {
		sum += uint32(udpSegment[len(udpSegment)-1]) << 8
	}
	for sum > 0xFFFF {
		sum = (sum & 0xFFFF) + (sum >> 16)
	}
	c := ^uint16(sum)
	if c == 0 {
		return 0xFFFF
	}
	return c
}
