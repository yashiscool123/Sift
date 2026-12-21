package tunnel

import (
	"fmt"
	"net"
	"sync"
)

// flowLanCache memoizes 5-tuple → LAN-blocked bool so packet-routed and
// full-tunnel flows resolve the owning app once per flow.
var flowLanCache sync.Map // string -> bool

// isLanDestination reports whether ip is a local/private destination covered by
// per-app LAN isolation: RFC1918, IPv6 ULA, link-local and loopback addresses.
// The synthetic VPN DNS addresses are never treated as LAN destinations.
func isLanDestination(ip net.IP) bool {
	if ip == nil {
		return false
	}
	if isVirtualDnsIP(ip) {
		return false
	}
	return ip.IsPrivate() || ip.IsLoopback() || ip.IsLinkLocalUnicast()
}

// isFlowLanBlocked enforces per-app LAN isolation at L4 (TCP/UDP). It only
// resolves the owning app for flows whose destination is a local/private IP so
// normal internet traffic pays no extra binder call.
func (e *Engine) isFlowLanBlocked(flow flowID, protocol int) bool {
	if e.lanBlockChecker == nil || !isLanDestination(flow.serverIP) {
		return false
	}
	cacheKey := fmt.Sprintf("%d|%s:%d|%s:%d", protocol, flow.appIP, flow.appPort, flow.serverIP, flow.serverPort)
	if cached, ok := flowLanCache.Load(cacheKey); ok {
		return cached.(bool)
	}
	pkg := e.appNameForFlow(flow, protocol)
	if pkg == "" {
		return false
	}
	blocked := e.lanBlockChecker.ShouldBlockLan(pkg)
	flowLanCache.Store(cacheKey, blocked)
	if blocked {
		protoName := "TCP"
		if protocol == ProtocolUDP {
			protoName = "UDP"
		}
		logf("BLOCKED LAN (%s): %s:%d -> %s:%d (by: lan_isolation, app: %s)",
			protoName, flow.appIP, flow.appPort, flow.serverIP, flow.serverPort, pkg)
		e.totalQueries.Add(1)
		e.blockedQueries.Add(1)
		if cb := e.logCallback; cb != nil {
			dest := flow.serverIP.String()
			go cb.OnDNSQuery(dest, true, 65, 0, pkg, dest, "lan_isolation")
		}
	}
	return blocked
}
