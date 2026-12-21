package tunnel

import (
	"encoding/binary"
	"fmt"
	"net"
	"net/netip"
	"strings"
	"sync"
)

// multiWgOutbound runs several WireGuard/AmneziaWG tunnels concurrently inside
// the single Android VpnService TUN. Outbound packets are assigned to the
// longest-prefix AllowedIPs match, source-NATed to that tunnel's interface
// address, and reverse-NATed on the way back so each tunnel sees its own peer
// address while Android apps keep using the shared VPN address.

type wgTunnelPlan struct {
	entry    WgTunnelEntry
	ipc      string
	prefixes []netip.Prefix
	ifaceV4  netip.Addr
	ifaceV6  netip.Addr
}

func buildWgTunnelPlans(entries []WgTunnelEntry) ([]*wgTunnelPlan, error) {
	if len(entries) == 0 {
		return nil, fmt.Errorf("no wireguard tunnels")
	}
	plans := make([]*wgTunnelPlan, 0, len(entries))
	for _, entry := range entries {
		ipc, err := BuildIpcConfig(&entry.Config)
		if err != nil {
			return nil, fmt.Errorf("tunnel %q IPC config: %w", entry.ID, err)
		}
		plan := &wgTunnelPlan{entry: entry, ipc: ipc}
		for _, raw := range entry.Config.Interface.Address {
			addrStr := strings.TrimSpace(strings.SplitN(raw, "/", 2)[0])
			addr, err := netip.ParseAddr(addrStr)
			if err != nil {
				continue
			}
			addr = addr.Unmap()
			if addr.Is4() && !plan.ifaceV4.IsValid() {
				plan.ifaceV4 = addr
			} else if addr.Is6() && !plan.ifaceV6.IsValid() {
				plan.ifaceV6 = addr
			}
		}
		for _, peer := range entry.Config.Peers {
			for _, raw := range peer.AllowedIPs {
				raw = strings.TrimSpace(raw)
				if raw == "" {
					continue
				}
				prefix, err := netip.ParsePrefix(raw)
				if err != nil {
					return nil, fmt.Errorf("tunnel %q allowed IP %q: %w", entry.ID, raw, err)
				}
				plan.prefixes = append(plan.prefixes, prefix.Masked())
			}
		}
		if len(plan.prefixes) == 0 {
			return nil, fmt.Errorf("tunnel %q has no AllowedIPs", entry.ID)
		}
		plans = append(plans, plan)
	}
	return plans, nil
}

func selectWgTunnel(plans []*wgTunnelPlan, dst netip.Addr) (int, *wgTunnelPlan) {
	dst = dst.Unmap()
	bestIdx := -1
	bestBits := -1
	for i, plan := range plans {
		for _, prefix := range plan.prefixes {
			if prefix.Contains(dst) && prefix.Bits() > bestBits {
				bestIdx = i
				bestBits = prefix.Bits()
			}
		}
	}
	if bestIdx < 0 {
		return -1, nil
	}
	return bestIdx, plans[bestIdx]
}

type wgPacketInfo struct {
	version int
	ihl     int
	proto   uint8
	srcIP   netip.Addr
	dstIP   netip.Addr
	srcPort uint16
	dstPort uint16
}

func parseWgPacket(packet []byte) (wgPacketInfo, bool) {
	if len(packet) < ipv4HeaderSize {
		return wgPacketInfo{}, false
	}
	switch packet[0] >> 4 {
	case 4:
		ihl := int(packet[0]&0x0F) * 4
		if ihl < ipv4HeaderSize || len(packet) < ihl+4 {
			return wgPacketInfo{}, false
		}
		proto := packet[9]
		if proto != ProtocolTCP && proto != ProtocolUDP {
			return wgPacketInfo{}, false
		}
		src, _ := netip.AddrFromSlice(packet[12:16])
		dst, _ := netip.AddrFromSlice(packet[16:20])
		return wgPacketInfo{
			version: 4, ihl: ihl, proto: proto,
			srcIP: src.Unmap(), dstIP: dst.Unmap(),
			srcPort: binary.BigEndian.Uint16(packet[ihl : ihl+2]),
			dstPort: binary.BigEndian.Uint16(packet[ihl+2 : ihl+4]),
		}, true
	case 6:
		if len(packet) < ipv6HeaderSize+4 {
			return wgPacketInfo{}, false
		}
		proto := packet[6]
		if proto != ProtocolTCP && proto != ProtocolUDP {
			return wgPacketInfo{}, false
		}
		src, _ := netip.AddrFromSlice(packet[8:24])
		dst, _ := netip.AddrFromSlice(packet[24:40])
		return wgPacketInfo{
			version: 6, ihl: ipv6HeaderSize, proto: proto,
			srcIP: src.Unmap(), dstIP: dst.Unmap(),
			srcPort: binary.BigEndian.Uint16(packet[ipv6HeaderSize : ipv6HeaderSize+2]),
			dstPort: binary.BigEndian.Uint16(packet[ipv6HeaderSize+2 : ipv6HeaderSize+4]),
		}, true
	default:
		return wgPacketInfo{}, false
	}
}

type wgNatKey struct {
	proto   uint8
	srcIP   netip.Addr
	dstIP   netip.Addr
	srcPort uint16
	dstPort uint16
}

const maxWgNatEntries = 8192

type wgNatTable struct {
	mu      sync.Mutex
	inbound map[wgNatKey]netip.Addr
}

func newWgNatTable() *wgNatTable {
	return &wgNatTable{inbound: make(map[wgNatKey]netip.Addr)}
}

func (t *wgNatTable) rememberInbound(key wgNatKey, originalSrc netip.Addr) {
	t.mu.Lock()
	defer t.mu.Unlock()
	if len(t.inbound) >= maxWgNatEntries {
		// Simple bounded cache: drop everything rather than grow without limit.
		clear(t.inbound)
	}
	t.inbound[key] = originalSrc
}

func (t *wgNatTable) lookupInbound(key wgNatKey) (netip.Addr, bool) {
	t.mu.Lock()
	defer t.mu.Unlock()
	addr, ok := t.inbound[key]
	return addr, ok
}

func (plan *wgTunnelPlan) interfaceAddrFor(family int) netip.Addr {
	if family == 4 && plan.ifaceV4.IsValid() {
		return plan.ifaceV4
	}
	if family == 6 && plan.ifaceV6.IsValid() {
		return plan.ifaceV6
	}
	return netip.Addr{}
}

// rewriteWgOutbound rewrites the packet source IP to the selected tunnel's
// interface address and records the reverse mapping. It returns true when the
// packet was changed.
func rewriteWgOutbound(packet []byte, plan *wgTunnelPlan, nat *wgNatTable) bool {
	info, ok := parseWgPacket(packet)
	if !ok {
		return false
	}
	if plan == nil || nat == nil {
		return false
	}
	target := plan.interfaceAddrFor(info.version)
	if !target.IsValid() || info.srcIP == target {
		return false
	}
	inKey := wgNatKey{
		proto:   info.proto,
		srcIP:   info.dstIP,
		dstIP:   target,
		srcPort: info.dstPort,
		dstPort: info.srcPort,
	}
	nat.rememberInbound(inKey, info.srcIP)
	writePacketIP(packet, info.version, true, target)
	recomputePacketChecksums(packet, info.version, info.ihl, info.proto)
	return true
}

// rewriteWgInbound restores the original app source address as the destination
// of a packet decrypted by a tunnel. It returns true when the packet changed.
func rewriteWgInbound(packet []byte, plan *wgTunnelPlan, nat *wgNatTable) bool {
	info, ok := parseWgPacket(packet)
	if !ok || plan == nil || nat == nil {
		return false
	}
	key := wgNatKey{
		proto:   info.proto,
		srcIP:   info.srcIP,
		dstIP:   info.dstIP,
		srcPort: info.srcPort,
		dstPort: info.dstPort,
	}
	origSrc, found := nat.lookupInbound(key)
	if !found || !origSrc.IsValid() || origSrc == info.dstIP {
		return false
	}
	writePacketIP(packet, info.version, false, origSrc)
	recomputePacketChecksums(packet, info.version, info.ihl, info.proto)
	return true
}

func writePacketIP(packet []byte, version int, source bool, addr netip.Addr) {
	if version == 4 {
		raw := addr.As4()
		if source {
			copy(packet[12:16], raw[:])
		} else {
			copy(packet[16:20], raw[:])
		}
		return
	}
	raw := addr.As16()
	if source {
		copy(packet[8:24], raw[:])
	} else {
		copy(packet[24:40], raw[:])
	}
}

func recomputePacketChecksums(packet []byte, version, ihl int, proto uint8) {
	if len(packet) < ihl {
		return
	}
	end := len(packet)
	if version == 4 {
		total := int(binary.BigEndian.Uint16(packet[2:4]))
		if total >= ihl && total <= len(packet) {
			end = total
		}
		packet[10], packet[11] = 0, 0
		binary.BigEndian.PutUint16(packet[10:12], checksumFold(sumWords(packet[:ihl])))
	} else {
		payloadLen := int(binary.BigEndian.Uint16(packet[4:6]))
		if ipv6HeaderSize+payloadLen <= len(packet) {
			end = ipv6HeaderSize + payloadLen
		}
	}
	if end < ihl+20 {
		return
	}
	segment := packet[ihl:end]
	if len(segment) < 8 {
		return
	}
	checksumOffset := 16
	if proto == ProtocolUDP {
		checksumOffset = 6
	}
	if checksumOffset+2 > len(segment) {
		return
	}
	if proto == ProtocolUDP && segment[6] == 0 && segment[7] == 0 && version == 4 {
		return
	}
	segment[checksumOffset], segment[checksumOffset+1] = 0, 0
	var sum uint32
	if version == 4 {
		sum += sumWords(packet[12:20])
		sum += uint32(proto)
		sum += uint32(len(segment))
	} else {
		sum += sumWords(packet[8:40])
		sum += uint32(len(segment)>>16) + uint32(len(segment)&0xffff)
		sum += uint32(proto)
	}
	sum += sumWords(segment)
	result := checksumFold(sum)
	if proto == ProtocolUDP && result == 0 {
		result = 0xffff
	}
	binary.BigEndian.PutUint16(segment[checksumOffset:checksumOffset+2], result)
}

func sumWords(data []byte) uint32 {
	var sum uint32
	for len(data) >= 2 {
		sum += uint32(binary.BigEndian.Uint16(data[:2]))
		data = data[2:]
	}
	if len(data) == 1 {
		sum += uint32(data[0]) << 8
	}
	return sum
}

func checksumFold(sum uint32) uint16 {
	for sum>>16 != 0 {
		sum = (sum & 0xffff) + (sum >> 16)
	}
	return ^uint16(sum)
}

type multiWgOutbound struct {
	mu       sync.Mutex
	plans    []*wgTunnelPlan
	adapters []*WgOutbound
	nats     []*wgNatTable
	running  bool
}

func newMultiWgOutbound(entries []WgTunnelEntry, writeTUN func([]byte), protectFn func(int) bool) (*multiWgOutbound, error) {
	plans, err := buildWgTunnelPlans(entries)
	if err != nil {
		return nil, err
	}
	out := &multiWgOutbound{plans: plans, nats: make([]*wgNatTable, len(plans))}
	cleanup := func() {
		for _, a := range out.adapters {
			a.Stop()
		}
		out.adapters = nil
	}
	for i, plan := range plans {
		nat := newWgNatTable()
		out.nats[i] = nat
		p := plan
		chTun := newChannelTUNWriter(func(pkt []byte) error {
			rewriteWgInbound(pkt, p, nat)
			if writeTUN != nil {
				writeTUN(pkt)
			}
			return nil
		})
		adapter, err := NewWgOutbound(chTun, plan.ipc, protectFn)
		if err != nil {
			cleanup()
			return nil, fmt.Errorf("tunnel %q adapter: %w", plan.entry.ID, err)
		}
		out.adapters = append(out.adapters, adapter)
	}
	return out, nil
}

func (m *multiWgOutbound) Name() string { return "wireguard-multi" }

func (m *multiWgOutbound) Start() error {
	m.mu.Lock()
	defer m.mu.Unlock()
	if m.running {
		return fmt.Errorf("multiWgOutbound already running")
	}
	for i, adapter := range m.adapters {
		if err := adapter.Start(); err != nil {
			for _, started := range m.adapters[:i] {
				started.Stop()
			}
			return fmt.Errorf("tunnel %q start: %w", m.plans[i].entry.ID, err)
		}
	}
	m.running = true
	logf("WireGuard multi-tunnel active: %d tunnel(s)", len(m.adapters))
	return nil
}

func (m *multiWgOutbound) Stop() {
	m.mu.Lock()
	defer m.mu.Unlock()
	for _, adapter := range m.adapters {
		adapter.Stop()
	}
	m.adapters = nil
	m.running = false
}

func (m *multiWgOutbound) HandlePacket(packet []byte, length int) {
	if length <= 0 || length > len(packet) {
		return
	}
	m.mu.Lock()
	plans := m.plans
	adapters := m.adapters
	nats := m.nats
	m.mu.Unlock()
	if len(adapters) == 0 {
		return
	}
	info, ok := parseWgPacket(packet[:length])
	if !ok {
		return
	}
	idx, plan := selectWgTunnel(plans, info.dstIP)
	if plan == nil || idx < 0 || idx >= len(adapters) {
		return
	}
	rewriteWgOutbound(packet[:length], plan, nats[idx])
	adapters[idx].HandlePacket(packet, length)
}

func (m *multiWgOutbound) SupportsStreams() bool { return false }

// helper for tests and diagnostics: resolve a net.IP through the route table.
func (m *multiWgOutbound) tunnelForIP(ip net.IP) (string, bool) {
	addr, ok := netip.AddrFromSlice(ip)
	if !ok {
		return "", false
	}
	_, plan := selectWgTunnel(m.plans, addr.Unmap())
	if plan == nil {
		return "", false
	}
	return plan.entry.ID, true
}
