package dns

import (
	"context"
	"crypto/tls"
	"fmt"
	"net"
	"net/http"
	"strconv"
	"strings"
	"sync"
	"time"

	miekgdns "github.com/miekg/dns"
	"github.com/apernet/quic-go"
	"github.com/apernet/quic-go/http3"
)

// DNSProtocol represents the DNS transport protocol.
type DNSProtocol int

const (
	ProtocolPlain DNSProtocol = iota
	ProtocolDoH
	ProtocolDoT
	ProtocolDoQ
	ProtocolODoH
	ProtocolDoH3
)

// ParseProtocol converts a string to DNSProtocol.
func ParseProtocol(s string) DNSProtocol {
	switch strings.ToUpper(s) {
	case "DOH":
		return ProtocolDoH
	case "DOH3", "H3":
		return ProtocolDoH3
	case "DOT":
		return ProtocolDoT
	case "DOQ":
		return ProtocolDoQ
	case "ODOH":
		return ProtocolODoH
	default:
		return ProtocolPlain
	}
}

// ProxyDialFunc dials a TCP connection to targetIP:targetPort through an active outbound proxy.
// Returns (conn, true, err) when handled by the proxy, or (nil, false, nil) to fall back to direct dialing.
type ProxyDialFunc func(targetIP net.IP, targetPort int) (net.Conn, bool, error)

// WgDnsQueryFunc forwards a raw DNS query packet through an active WireGuard tunnel
// when the configured DNS server is reachable only inside the tunnel.
type WgDnsQueryFunc func(rawQuery []byte, server string) ([]byte, error)

// Resolver handles DNS query forwarding across multiple protocols.
type Resolver struct {
	mu sync.RWMutex

	primaryServer   string
	fallbackServer  string
	dohURL          string
	odohRelayURL    string
	odohCache       odohConfigCache
	protocol        DNSProtocol
	protectSocketFn func(fd int) bool
	proxyDialer     ProxyDialFunc
	wgDnsForwarder  WgDnsQueryFunc

	// Split-DNS: route queries for specific zones to a different DNS server
	splitDNS   string
	splitZones []string

	// HTTP client for DoH and ODoH (reusable)
	httpClient *http.Client
	// HTTP/3 client for DoH3 (RFC 9114 over QUIC)
	h3Client *http.Client
	// QUIC connection for DoQ (reusable)
	quicMu        sync.Mutex
	quicConn      *quic.Conn
	quicTransport *quic.Transport
	quicUDPConn   *net.UDPConn
	quicServer    string

	// Local response cache and ODoH relay rotation
	cache           dnsResponseCache
	odohRelayCursor uint64
}

const (
	connectTimeout  = 5 * time.Second
	queryTimeoutUDP = 4 * time.Second
	queryTimeoutDoH = 5 * time.Second
	queryTimeoutDoT = 5 * time.Second
	queryTimeoutDoQ = 5 * time.Second
)

// NewResolver creates a new DNS resolver.
func NewResolver(protectFn func(fd int) bool) *Resolver {
	r := &Resolver{
		protocol:        ProtocolPlain,
		primaryServer:   "9.9.9.9",
		fallbackServer:  "94.140.14.14",
		protectSocketFn: protectFn,
	}

	dialer := &protectedDialer{protectFn: protectFn, resolver: r}
	transport := &http.Transport{
		DialContext:         dialer.DialContext,
		MaxIdleConns:        10,
		IdleConnTimeout:     30 * time.Second,
		TLSHandshakeTimeout: connectTimeout,
		ForceAttemptHTTP2:   true,
	}
	r.httpClient = &http.Client{
		Transport: transport,
		Timeout:   queryTimeoutDoH,
	}

	h3Transport := &http3.Transport{
		TLSClientConfig: &tls.Config{
			MinVersion: tls.VersionTLS13,
		},
		QUICConfig: &quic.Config{
			MaxIdleTimeout: 30 * time.Second,
		},
		Dial: func(ctx context.Context, addr string, tlsCfg *tls.Config, cfg *quic.Config) (*quic.Conn, error) {
			host, port, err := net.SplitHostPort(addr)
			if err != nil {
				host = addr
				port = "443"
			}
			targetIP := host
			if net.ParseIP(host) == nil {
				targetIP = resolveBootstrapIP(host, r)
				if targetIP == "" {
					ips, err := net.LookupHost(host)
					if err != nil || len(ips) == 0 {
						return nil, fmt.Errorf("DoH3 resolve %s: %w", host, err)
					}
					targetIP = ips[0]
				}
			}
			udpAddr, err := net.ResolveUDPAddr("udp", net.JoinHostPort(targetIP, port))
			if err != nil {
				return nil, fmt.Errorf("DoH3 resolve UDP: %w", err)
			}
			udpConn, err := net.ListenUDP("udp", nil)
			if err != nil {
				return nil, fmt.Errorf("DoH3 listen: %w", err)
			}
			if protectFn != nil {
				if rawConn, err := udpConn.SyscallConn(); err == nil {
					rawConn.Control(func(fd uintptr) {
						protectFn(int(fd))
					})
				}
			}
			tr := &quic.Transport{Conn: udpConn}
			conn, err := tr.Dial(ctx, udpAddr, tlsCfg, cfg)
			if err != nil {
				_ = tr.Close()
				_ = udpConn.Close()
				return nil, err
			}
			go func() {
				<-conn.Context().Done()
				_ = tr.Close()
				_ = udpConn.Close()
			}()
			return conn, nil
		},
	}
	r.h3Client = &http.Client{
		Transport: h3Transport,
		Timeout:   queryTimeoutDoH,
	}

	return r
}

// Configure updates the resolver configuration.
func (r *Resolver) Configure(protocol DNSProtocol, primary, fallback, dohURL string) {
	r.mu.Lock()
	defer r.mu.Unlock()

	r.protocol = protocol
	if isUsableDNSAddress(primary) {
		r.primaryServer = strings.TrimSpace(primary)
	}
	if fallback == "none" {
		r.fallbackServer = ""
	} else if isUsableDNSAddress(fallback) {
		r.fallbackServer = strings.TrimSpace(fallback)
	} else if isUsableDNSAddress(primary) {
		r.fallbackServer = ""
	}
	r.dohURL = dohURL

	if protocol != ProtocolDoQ {
		r.resetQUICConn()
	}
}

func isUsableDNSAddress(addr string) bool {
	s := strings.TrimSpace(addr)
	if s == "" {
		return false
	}
	host := s
	if h, _, err := net.SplitHostPort(s); err == nil {
		host = h
	}
	if host == "0.0.0.0" || host == "::" {
		return false
	}
	return true
}

// SetODoHRelay configures the relay URL for Oblivious DoH (RFC 9230).
func (r *Resolver) SetODoHRelay(relayURL string) {
	r.mu.Lock()
	defer r.mu.Unlock()
	r.odohRelayURL = relayURL
}

// ClearCache drops all locally cached DNS responses.
func (r *Resolver) ClearCache() {
	r.cache.clear()
}

// SetWgDnsForwarder sets an optional callback for querying internal VPN DNS servers
// through the active WireGuard tunnel.
func (r *Resolver) SetWgDnsForwarder(fn WgDnsQueryFunc) {
	r.mu.Lock()
	r.wgDnsForwarder = fn
	r.mu.Unlock()
}

// SetProxyDialer sets an optional callback used to route upstream DNS TCP
// connections through an active outbound proxy.
func (r *Resolver) SetProxyDialer(fn ProxyDialFunc) {
	r.mu.Lock()
	r.proxyDialer = fn
	r.mu.Unlock()
	if r.httpClient != nil {
		r.httpClient.CloseIdleConnections()
	}
}

func (r *Resolver) dialProxy(targetIP net.IP, targetPort int) (net.Conn, bool, error) {
	if r == nil || targetIP == nil || targetPort <= 0 {
		return nil, false, nil
	}
	r.mu.RLock()
	fn := r.proxyDialer
	r.mu.RUnlock()
	if fn == nil {
		return nil, false, nil
	}
	return fn(targetIP, targetPort)
}

// SetSplitDNS configures split-DNS zones and their upstream DNS server.
func (r *Resolver) SetSplitDNS(dnsServer string, zones []string) {
	r.mu.Lock()
	defer r.mu.Unlock()

	r.splitDNS = dnsServer
	r.splitZones = zones
}

// SplitDNS returns the configured split DNS server.
func (r *Resolver) SplitDNS() string {
	r.mu.RLock()
	defer r.mu.RUnlock()
	return r.splitDNS
}

// SplitZones returns a copy of the configured split DNS zones.
func (r *Resolver) SplitZones() []string {
	r.mu.RLock()
	defer r.mu.RUnlock()
	zones := make([]string, len(r.splitZones))
	copy(zones, r.splitZones)
	return zones
}

// MatchesSplitZone checks if a domain matches any configured split-DNS zone.
func (r *Resolver) MatchesSplitZone(domain string) bool {
	r.mu.RLock()
	defer r.mu.RUnlock()
	return r.matchesSplitZone(domain)
}

func (r *Resolver) matchesSplitZone(domain string) bool {
	clean := strings.TrimSuffix(strings.ToLower(domain), ".")
	for _, zone := range r.splitZones {
		z := strings.TrimSuffix(strings.ToLower(zone), ".")
		if clean == z || strings.HasSuffix(clean, "."+z) {
			return true
		}
	}
	return false
}

// queryPlainUnprotected sends a plain UDP query without socket protection.
func (r *Resolver) queryPlainUnprotected(rawQuery []byte, server string) ([]byte, error) {
	host := server
	port := "53"
	if h, p, err := net.SplitHostPort(server); err == nil {
		host = h
		port = p
	}

	conn, err := net.DialTimeout("udp", net.JoinHostPort(host, port), connectTimeout)
	if err != nil {
		return nil, fmt.Errorf("unprotected dial: %w", err)
	}
	defer conn.Close()

	conn.SetDeadline(time.Now().Add(queryTimeoutUDP))

	if _, err := conn.Write(rawQuery); err != nil {
		return nil, fmt.Errorf("unprotected write: %w", err)
	}

	buf := make([]byte, 4096)
	n, err := conn.Read(buf)
	if err != nil {
		return nil, fmt.Errorf("unprotected read: %w", err)
	}

	return buf[:n], nil
}

// Resolve sends a raw DNS query to the configured upstream server.
// Query identity masking, response restoration and local caching are applied
// here so every transport benefits from them.
func (r *Resolver) Resolve(rawQuery []byte) ([]byte, error) {
	key := cacheKey(rawQuery)
	if cached, ok := r.cache.get(key); ok {
		return cached, nil
	}
	masked, mask, _ := prepareQuery(rawQuery)
	r.mu.RLock()
	protocol := r.protocol
	primary := r.primaryServer
	fallback := r.fallbackServer
	dohURL := r.dohURL
	splitDNS := r.splitDNS
	hasSplitZones := len(r.splitZones) > 0
	r.mu.RUnlock()

	if hasSplitZones && splitDNS != "" {
		var msg miekgdns.Msg
		if err := msg.Unpack(rawQuery); err == nil && len(msg.Question) > 0 {
			domain := msg.Question[0].Name
			r.mu.RLock()
			isSplit := r.matchesSplitZone(domain)
			r.mu.RUnlock()
			if isSplit {
				return r.queryPlain(rawQuery, splitDNS)
			}
		}
	}

	resp, err := r.query(masked, protocol, primary, dohURL)
	if err != nil && fallback != "" && fallback != "none" && fallback != primary {
		resp, err = r.query(masked, ProtocolPlain, fallback, "")
	}
	if err != nil {
		return nil, err
	}
	resp = restoreResponse(resp, mask)
	r.cache.put(key, resp, responseTTL(resp))
	return resp, nil
}

func isInternalTunnelIP(ip net.IP) bool {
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

// query executes a DNS query using the specified protocol.
func (r *Resolver) query(rawQuery []byte, protocol DNSProtocol, server, dohURL string) ([]byte, error) {
	switch protocol {
	case ProtocolDoH:
		return r.queryDoH(rawQuery, dohURL)
	case ProtocolDoH3:
		return r.queryDoH3(rawQuery, dohURL)
	case ProtocolDoT:
		return r.queryDoT(rawQuery, server)
	case ProtocolDoQ:
		target := dohURL
		if target == "" {
			target = server
		}
		return r.queryDoQ(rawQuery, target)
	case ProtocolODoH:
		r.mu.RLock()
		relayURL := r.odohRelayURL
		r.mu.RUnlock()
		return r.queryODoH(rawQuery, dohURL, relayURL)
	default:
		return r.queryPlain(rawQuery, server)
	}
}

// queryPlain sends a plain DNS query, upgrading to DNS-over-TCP via proxyDialer
// when an outbound proxy is active, or falling back to protected UDP.
func (r *Resolver) queryPlain(rawQuery []byte, server string) ([]byte, error) {
	if !isUsableDNSAddress(server) {
		return nil, fmt.Errorf("invalid upstream DNS server %q", server)
	}
	host := strings.TrimSpace(server)
	port := "53"
	if h, p, err := net.SplitHostPort(host); err == nil {
		host = h
		port = p
	}

	if portNum, err := strconv.Atoi(port); err == nil && portNum > 0 {
		if ip := net.ParseIP(host); ip != nil {
			r.mu.RLock()
			wgFwd := r.wgDnsForwarder
			r.mu.RUnlock()
			if wgFwd != nil && isInternalTunnelIP(ip) {
				if resp, fwdErr := wgFwd(rawQuery, net.JoinHostPort(host, port)); fwdErr == nil {
					return resp, nil
				}
			}
			if proxyConn, used, dialErr := r.dialProxy(ip, portNum); used {
				if dialErr != nil {
					return nil, fmt.Errorf("plain proxy dial: %w", dialErr)
				}
				return exchangeDNSOverConn(rawQuery, proxyConn)
			}
		}
	}

	udpAddr, err := net.ResolveUDPAddr("udp", net.JoinHostPort(host, port))
	if err != nil {
		return nil, fmt.Errorf("plain resolve: %w", err)
	}

	conn, err := net.ListenUDP("udp", nil)
	if err != nil {
		return nil, fmt.Errorf("plain listen: %w", err)
	}
	defer conn.Close()

	if r.protectSocketFn != nil {
		rawConn, err := conn.SyscallConn()
		if err == nil {
			rawConn.Control(func(fd uintptr) {
				r.protectSocketFn(int(fd))
			})
		}
	}

	conn.SetDeadline(time.Now().Add(queryTimeoutUDP))

	if _, err := conn.WriteTo(rawQuery, udpAddr); err != nil {
		return nil, fmt.Errorf("plain write: %w", err)
	}

	buf := make([]byte, 4096)
	n, _, err := conn.ReadFrom(buf)
	if err != nil {
		return nil, fmt.Errorf("plain read: %w", err)
	}

	return buf[:n], nil
}

func exchangeDNSOverConn(rawQuery []byte, conn net.Conn) ([]byte, error) {
	co := &miekgdns.Conn{Conn: conn}
	defer co.Close()

	var req miekgdns.Msg
	if err := req.Unpack(rawQuery); err != nil {
		return nil, fmt.Errorf("plain tcp unpack: %w", err)
	}

	client := &miekgdns.Client{
		Net:     "tcp",
		Timeout: queryTimeoutUDP,
	}
	resp, _, err := client.ExchangeWithConn(&req, co)
	if err != nil {
		return nil, fmt.Errorf("plain tcp exchange: %w", err)
	}
	return resp.Pack()
}

// Shutdown cleans up resolver resources.
func (r *Resolver) Shutdown() {
	r.resetQUICConn()
	r.httpClient.CloseIdleConnections()
	if r.h3Client != nil {
		r.h3Client.CloseIdleConnections()
	}
}

// ResolveARecord resolves a domain's A record via a protected plain DNS query.
func (r *Resolver) ResolveARecord(domain, dnsServer string) (net.IP, error) {
	msg := new(miekgdns.Msg)
	msg.SetQuestion(miekgdns.Fqdn(domain), miekgdns.TypeA)
	msg.RecursionDesired = true

	rawQuery, err := msg.Pack()
	if err != nil {
		return nil, fmt.Errorf("pack query: %w", err)
	}

	resp, err := r.queryPlain(rawQuery, dnsServer)
	if err != nil {
		return nil, err
	}

	var respMsg miekgdns.Msg
	if err := respMsg.Unpack(resp); err != nil {
		return nil, fmt.Errorf("unpack response: %w", err)
	}

	for _, rr := range respMsg.Answer {
		if a, ok := rr.(*miekgdns.A); ok {
			return a.A.To4(), nil
		}
	}

	return nil, fmt.Errorf("no A record for %s", domain)
}
