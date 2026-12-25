package tunnel

import (
	"bufio"
	"context"
	"errors"
	"fmt"
	"io"
	"net"
	"net/http"
	"strconv"
	"strings"
	"sync"
	"time"

	"github.com/nqmgaming/blockads-tunnel/internal/proxy"
)

// LocalProxy is a loopback HTTP proxy that sends all TCP connections through one outbound proxy node.
type LocalProxy struct {
	listener net.Listener
	client   proxy.Client
	closed   chan struct{}
	once     sync.Once
}

// StartLocalProxy starts a loopback HTTP proxy for the given proxy protocol and config JSON.
func StartLocalProxy(protocol string, configJSON string, listenAddr string) (*LocalProxy, error) {
	if !isLoopbackListenAddr(listenAddr) {
		return nil, errors.New("local proxy must listen on 127.0.0.1")
	}
	engine := NewEngine()
	if err := engine.SetProxyNodeConfig(protocol, configJSON); err != nil {
		return nil, err
	}
	holder := engine.proxyClient.Load()
	if holder == nil || *holder == nil {
		return nil, errors.New("proxy client is not ready")
	}
	return newLocalProxy(*holder, listenAddr)
}

func newLocalProxy(client proxy.Client, listenAddr string) (*LocalProxy, error) {
	ln, err := net.Listen("tcp4", listenAddr)
	if err != nil {
		return nil, err
	}
	p := &LocalProxy{listener: ln, client: client, closed: make(chan struct{})}
	go p.serve()
	return p, nil
}

// Addr returns the loopback listen address, for example 127.0.0.1:51234.
func (p *LocalProxy) Addr() string { return p.listener.Addr().String() }

// Close stops accepting new proxy connections.
func (p *LocalProxy) Close() error {
	var err error
	p.once.Do(func() {
		close(p.closed)
		err = p.listener.Close()
	})
	return err
}

func (p *LocalProxy) serve() {
	for {
		conn, err := p.listener.Accept()
		if err != nil {
			select {
			case <-p.closed:
				return
			default:
				continue
			}
		}
		go p.handle(conn)
	}
}

func (p *LocalProxy) handle(conn net.Conn) {
	defer conn.Close()
	reader := bufio.NewReader(conn)
	req, err := http.ReadRequest(reader)
	if err != nil {
		return
	}
	if req.Method == http.MethodConnect {
		p.handleTunnel(conn, reader, req)
		return
	}
	p.handleForward(conn, reader, req)
}

func (p *LocalProxy) handleTunnel(conn net.Conn, reader *bufio.Reader, req *http.Request) {
	host, port, err := splitTarget(req.Host, 443)
	if err != nil {
		writeProxyError(conn, http.StatusBadRequest, err.Error())
		return
	}
	remote, err := p.dial(host, port)
	if err != nil {
		writeProxyError(conn, http.StatusBadGateway, err.Error())
		return
	}
	defer remote.Close()
	if _, err := io.WriteString(conn, "HTTP/1.1 200 Connection Established\r\n\r\n"); err != nil {
		return
	}
	relay(conn, reader, remote)
}

func (p *LocalProxy) handleForward(conn net.Conn, reader *bufio.Reader, req *http.Request) {
	if req.URL == nil || !req.URL.IsAbs() {
		writeProxyError(conn, http.StatusBadRequest, "proxy request needs an absolute URL")
		return
	}
	host, port, err := splitTarget(req.URL.Host, 80)
	if err != nil {
		writeProxyError(conn, http.StatusBadRequest, err.Error())
		return
	}
	remote, err := p.dial(host, port)
	if err != nil {
		writeProxyError(conn, http.StatusBadGateway, err.Error())
		return
	}
	defer remote.Close()
	req.RequestURI = ""
	req.URL.Scheme = ""
	req.URL.Host = ""
	req.Close = true
	req.Header.Del("Proxy-Connection")
	req.Header.Del("Proxy-Authorization")
	req.Header.Set("Connection", "close")
	if err := req.Write(remote); err != nil {
		return
	}
	_, _ = io.Copy(conn, remote)
}

func (p *LocalProxy) dial(host string, port int) (net.Conn, error) {
	if ip := net.ParseIP(host); ip != nil {
		return p.client.DialTCP(ip, port)
	}
	ctx, cancel := context.WithTimeout(context.Background(), 10*time.Second)
	defer cancel()
	addresses, err := net.DefaultResolver.LookupIPAddr(ctx, host)
	if err != nil || len(addresses) == 0 {
		return nil, fmt.Errorf("cannot resolve %s", host)
	}
	var picked net.IP
	for _, address := range addresses {
		if v4 := address.IP.To4(); v4 != nil {
			picked = v4
			break
		}
	}
	if picked == nil {
		picked = addresses[0].IP
	}
	return p.client.DialTCP(picked, port)
}

func relay(conn net.Conn, reader *bufio.Reader, remote net.Conn) {
	done := make(chan struct{})
	go func() {
		_, _ = io.Copy(remote, reader)
		if writer, ok := remote.(interface{ CloseWrite() error }); ok {
			_ = writer.CloseWrite()
		}
		close(done)
	}()
	_, _ = io.Copy(conn, remote)
	if writer, ok := conn.(interface{ CloseWrite() error }); ok {
		_ = writer.CloseWrite()
	}
	<-done
}

func splitTarget(value string, defaultPort int) (string, int, error) {
	host, portText, err := net.SplitHostPort(strings.TrimSpace(value))
	if err != nil {
		host = strings.Trim(strings.TrimSpace(value), "[]")
		portText = strconv.Itoa(defaultPort)
	}
	if host == "" {
		return "", 0, errors.New("missing proxy target host")
	}
	port, err := strconv.Atoi(portText)
	if err != nil || port < 1 || port > 65535 {
		return "", 0, errors.New("invalid proxy target port")
	}
	return host, port, nil
}

func writeProxyError(conn net.Conn, status int, message string) {
	body := message + "\n"
	_, _ = fmt.Fprintf(conn, "HTTP/1.1 %d %s\r\nContent-Type: text/plain\r\nContent-Length: %d\r\nConnection: close\r\n\r\n%s",
		status, http.StatusText(status), len(body), body)
}

func isLoopbackListenAddr(listenAddr string) bool {
	host, _, err := net.SplitHostPort(strings.TrimSpace(listenAddr))
	if err != nil {
		return false
	}
	ip := net.ParseIP(host)
	return ip != nil && ip.IsLoopback()
}
