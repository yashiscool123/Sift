// Command dnsprobe sends A/AAAA queries to a DNS server (for loopback checks).
// Usage: dnsprobe -server 127.0.0.1:53053 [-net udp|tcp] [-type A|AAAA] name...
package main

import (
	"flag"
	"fmt"
	"os"
	"strings"
	"time"

	"github.com/miekg/dns"
)

func main() {
	server := flag.String("server", "127.0.0.1:53053", "DNS server address")
	network := flag.String("net", "udp", "udp or tcp")
	qtypeName := flag.String("type", "A", "A or AAAA")
	flag.Parse()

	qtype, ok := dns.StringToType[strings.ToUpper(*qtypeName)]
	if !ok {
		fmt.Fprintf(os.Stderr, "unsupported type %s\n", *qtypeName)
		os.Exit(2)
	}

	client := &dns.Client{Net: *network, Timeout: 4 * time.Second}
	code := 0
	for _, name := range flag.Args() {
		m := new(dns.Msg)
		m.SetQuestion(dns.Fqdn(name), qtype)
		m.RecursionDesired = true
		resp, rtt, err := client.Exchange(m, *server)
		if err != nil {
			fmt.Printf("%s %s: ERROR %v\n", *network, name, err)
			code = 1
			continue
		}
		var answers []string
		for _, rr := range resp.Answer {
			answers = append(answers, strings.TrimPrefix(rr.String(), name+".\t"))
		}
		fmt.Printf("%s %s %s: rcode=%s answers=[%s] rtt=%s\n",
			*network, name, dns.TypeToString[qtype], dns.RcodeToString[resp.Rcode],
			strings.Join(answers, "; "), rtt.Round(time.Millisecond))
	}
	os.Exit(code)
}
