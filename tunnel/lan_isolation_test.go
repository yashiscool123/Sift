package tunnel

import (
	"net"
	"testing"
)

type fakeLanChecker struct {
	block map[string]bool
}

func (f *fakeLanChecker) ShouldBlockLan(appName string) bool {
	return f.block[appName]
}

func TestIsLanDestination(t *testing.T) {
	lan := []string{
		"10.0.0.5", "172.16.4.9", "192.168.1.20", "169.254.1.2", "127.0.0.1",
		"fc00::1", "fd12::5", "fe80::1", "::1",
	}
	for _, raw := range lan {
		if !isLanDestination(net.ParseIP(raw)) {
			t.Errorf("%s should be treated as LAN", raw)
		}
	}
	notLan := []string{"1.1.1.1", "8.8.8.8", "2001:4860:4860::8888", "100.64.100.1", "fd00::1"}
	for _, raw := range notLan {
		if isLanDestination(net.ParseIP(raw)) {
			t.Errorf("%s should not be treated as LAN", raw)
		}
	}
}

func TestIsFlowLanBlocked(t *testing.T) {
	flow := flowID{
		appIP:      net.ParseIP("100.64.100.2"),
		appPort:    41000,
		serverIP:   net.ParseIP("192.168.1.50"),
		serverPort: 445,
	}

	t.Run("only LAN destinations consult the checker", func(t *testing.T) {
		uidPackageCache.Clear()
		flowLanCache.Clear()
		e := NewEngine()
		uidr := &countingUIDResolver{uid: 10300}
		pkgr := &countingPackageResolver{pkg: "com.blocked.app"}
		e.SetUIDResolver(uidr)
		e.SetAppUidResolver(pkgr)
		e.SetLanBlockChecker(&fakeLanChecker{block: map[string]bool{"com.blocked.app": true}})

		internet := flow
		internet.serverIP = net.ParseIP("1.1.1.1")
		if e.isFlowLanBlocked(internet, ProtocolTCP) {
			t.Fatal("internet flow must not be LAN-blocked")
		}
		if uidr.calls.Load() != 0 || pkgr.calls.Load() != 0 {
			t.Fatalf("internet flow resolved UID: uidr=%d pkgr=%d", uidr.calls.Load(), pkgr.calls.Load())
		}
		if !e.isFlowLanBlocked(flow, ProtocolTCP) {
			t.Fatal("LAN flow for blocked app should be dropped")
		}
	})

	t.Run("allowed app keeps LAN access", func(t *testing.T) {
		uidPackageCache.Clear()
		flowLanCache.Clear()
		e := NewEngine()
		e.SetUIDResolver(&countingUIDResolver{uid: 10301})
		e.SetAppUidResolver(&countingPackageResolver{pkg: "com.allowed.app"})
		e.SetLanBlockChecker(&fakeLanChecker{block: map[string]bool{"com.blocked.app": true}})
		if e.isFlowLanBlocked(flow, ProtocolUDP) {
			t.Fatal("allowed app should keep LAN access")
		}
	})
}

func TestClassifyPacketFirewallLanIsolation(t *testing.T) {
	pkt := make([]byte, 40)
	pkt[0] = 0x45
	pkt[9] = ProtocolTCP
	copy(pkt[12:16], net.ParseIP("100.64.100.2").To4())
	copy(pkt[16:20], net.ParseIP("192.168.1.50").To4())
	pkt[32] = 0x50

	uidPackageCache.Clear()
	flowLanCache.Clear()
	e := NewEngine()
	e.SetUIDResolver(&countingUIDResolver{uid: 10302})
	e.SetAppUidResolver(&countingPackageResolver{pkg: "com.blocked.app"})
	e.SetLanBlockChecker(&fakeLanChecker{block: map[string]bool{"com.blocked.app": true}})
	e.SetFirewallEnabled(false)

	if got := e.classifyPacketFirewall(pkt, len(pkt)); got != packetActionReset {
		t.Fatalf("LAN TCP packet for blocked app = %v, want reset", got)
	}
}
