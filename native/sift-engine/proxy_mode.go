package main

import (
	"bufio"
	"flag"
	"fmt"
	"os"
	"os/signal"
	"strings"
	"syscall"

	tunnel "github.com/nqmgaming/blockads-tunnel"
)

func addProxyFlags() (config *string, protocol *string, listen *string) {
	config = flag.String("proxy-config", "", "path to proxy outbound JSON config")
	protocol = flag.String("proxy-protocol", "", "proxy protocol for the local forwarder")
	listen = flag.String("proxy-listen", "127.0.0.1:0", "loopback listen address for the local proxy")
	return config, protocol, listen
}

// runProxyMode serves a loopback HTTP proxy that forwards through one proxy node.
func runProxyMode(configPath, protocol, listenAddr string) int {
	data, err := os.ReadFile(configPath)
	if err != nil {
		fmt.Fprintln(os.Stderr, "proxy config read failed:", err)
		return 1
	}
	server, err := tunnel.StartLocalProxy(protocol, strings.TrimSpace(string(data)), listenAddr)
	if err != nil {
		fmt.Fprintln(os.Stderr, "local proxy start failed:", err)
		return 1
	}
	defer server.Close()
	fmt.Printf("PROXY_READY %s\n", server.Addr())
	_ = os.Stdout.Sync()

	stop := make(chan struct{})
	go func() {
		scanner := bufio.NewScanner(os.Stdin)
		for scanner.Scan() {
			if strings.EqualFold(strings.TrimSpace(scanner.Text()), "STOP") {
				break
			}
		}
		close(stop)
	}()
	signals := make(chan os.Signal, 1)
	signal.Notify(signals, os.Interrupt, syscall.SIGTERM)
	select {
	case <-stop:
	case <-signals:
	}
	return 0
}
