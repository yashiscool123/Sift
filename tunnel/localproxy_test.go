package tunnel

import (
	"bufio"
	"io"
	"net"
	"net/http"
	"net/http/httptest"
	"net/url"
	"strconv"
	"strings"
	"testing"
)

func mustParseURL(t *testing.T, raw string) *url.URL {
	t.Helper()
	parsed, err := url.Parse(raw)
	if err != nil {
		t.Fatalf("parse url %q: %v", raw, err)
	}
	return parsed
}

type directTestProxy struct{}

func (directTestProxy) DialTCP(targetIP net.IP, targetPort int) (net.Conn, error) {
	return net.Dial("tcp", net.JoinHostPort(targetIP.String(), strconv.Itoa(targetPort)))
}
func (directTestProxy) ServerAddress() string          { return "test" }
func (directTestProxy) Protocol() string               { return "test" }
func (directTestProxy) Tag() string                    { return "test" }
func (directTestProxy) SetProtectFn(func(fd int) bool) {}

func TestLocalProxy_ForwardsConnectAndPlainHttp(t *testing.T) {
	upstream := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		_, _ = w.Write([]byte("ok"))
	}))
	defer upstream.Close()
	proxyServer, err := newLocalProxy(directTestProxy{}, "127.0.0.1:0")
	if err != nil {
		t.Fatalf("newLocalProxy: %v", err)
	}
	defer proxyServer.Close()

	client := &http.Client{Transport: &http.Transport{
		Proxy: http.ProxyURL(mustParseURL(t, "http://"+proxyServer.Addr())),
	}}
	resp, err := client.Get(upstream.URL)
	if err != nil {
		t.Fatalf("GET through proxy: %v", err)
	}
	body, _ := io.ReadAll(resp.Body)
	_ = resp.Body.Close()
	if string(body) != "ok" {
		t.Fatalf("body = %q, want ok", body)
	}
}

func TestLocalProxy_ConnectReachesTcpServer(t *testing.T) {
	echo, err := net.Listen("tcp4", "127.0.0.1:0")
	if err != nil {
		t.Fatalf("listen: %v", err)
	}
	defer echo.Close()
	go func() {
		conn, acceptErr := echo.Accept()
		if acceptErr == nil {
			defer conn.Close()
			_, _ = io.Copy(conn, conn)
		}
	}()
	proxyServer, err := newLocalProxy(directTestProxy{}, "127.0.0.1:0")
	if err != nil {
		t.Fatalf("newLocalProxy: %v", err)
	}
	defer proxyServer.Close()

	conn, err := net.Dial("tcp", proxyServer.Addr())
	if err != nil {
		t.Fatalf("dial proxy: %v", err)
	}
	defer conn.Close()
	_, _ = io.WriteString(conn, "CONNECT "+echo.Addr().String()+" HTTP/1.1\r\nHost: "+echo.Addr().String()+"\r\n\r\n")
	reader := bufio.NewReader(conn)
	status, err := reader.ReadString('\n')
	if err != nil || !strings.Contains(status, "200") {
		t.Fatalf("CONNECT status = %q, %v", status, err)
	}
	for {
		line, readErr := reader.ReadString('\n')
		if readErr != nil || line == "\r\n" {
			break
		}
	}
	_, _ = io.WriteString(conn, "ping")
	reply := make([]byte, 4)
	if _, err := io.ReadFull(reader, reply); err != nil {
		t.Fatalf("read tunneled reply: %v", err)
	}
	if string(reply) != "ping" {
		t.Fatalf("reply = %q, want ping", reply)
	}
}
