package main

import (
	"bufio"
	"fmt"
	"os"
	"strings"
	"sync"

	tunnel "github.com/nqmgaming/blockads-tunnel"
)

// ruleChecker is an in-memory DomainChecker backed by a rules file.
// It implements the tunnel.DomainChecker interface that the Android app
// supplies from Kotlin.
type ruleChecker struct {
	mu     sync.RWMutex
	exact  map[string]bool // domain -> true block, false allow
	suffix map[string]bool // domain suffix -> true block, false allow
}

func newRuleChecker() *ruleChecker {
	return &ruleChecker{exact: map[string]bool{}, suffix: map[string]bool{}}
}

// loadRules reads Sift rule lines. Accepted forms:
//
//	HOST,example.com,REJECT        exact block
//	HOST-SUFFIX,example.com,PASS   suffix allow (wins over block)
//	example.com                    bare domain = suffix block
//
// REJECT and REJECT-DROP block; PASS, PASS-RULE and DIRECT allow. Other
// policies and types are reported as skipped.
func (c *ruleChecker) loadRules(path string) (loaded int, skipped []string, err error) {
	f, err := os.Open(path)
	if err != nil {
		return 0, nil, err
	}
	defer f.Close()

	c.mu.Lock()
	defer c.mu.Unlock()

	scanner := bufio.NewScanner(f)
	lineNo := 0
	for scanner.Scan() {
		lineNo++
		line := strings.TrimSpace(scanner.Text())
		if line == "" || strings.HasPrefix(line, "#") || strings.HasPrefix(line, "!") {
			continue
		}
		parts := strings.Split(line, ",")
		if len(parts) == 1 {
			domain := normalizeDomain(parts[0])
			if domain == "" {
				skipped = append(skipped, fmt.Sprintf("line %d: invalid domain", lineNo))
				continue
			}
			c.suffix[domain] = true
			loaded++
			continue
		}
		if len(parts) != 3 {
			skipped = append(skipped, fmt.Sprintf("line %d: expected TYPE,param,POLICY", lineNo))
			continue
		}
		ruleType := strings.ToUpper(strings.TrimSpace(parts[0]))
		domain := normalizeDomain(parts[1])
		policy := strings.ToUpper(strings.TrimSpace(parts[2]))
		if domain == "" {
			skipped = append(skipped, fmt.Sprintf("line %d: invalid domain", lineNo))
			continue
		}
		var block bool
		switch policy {
		case "REJECT", "REJECT-DROP":
			block = true
		case "PASS", "PASS-RULE", "DIRECT":
			block = false
		default:
			skipped = append(skipped, fmt.Sprintf("line %d: unsupported policy %s", lineNo, policy))
			continue
		}
		switch ruleType {
		case "HOST":
			// Exact allow must win over an exact block on the same name.
			if prev, ok := c.exact[domain]; ok && !prev && block {
				skipped = append(skipped, fmt.Sprintf("line %d: domain already allowed", lineNo))
				continue
			}
			c.exact[domain] = block
		case "HOST-SUFFIX":
			if prev, ok := c.suffix[domain]; ok && !prev && block {
				skipped = append(skipped, fmt.Sprintf("line %d: suffix already allowed", lineNo))
				continue
			}
			c.suffix[domain] = block
		default:
			skipped = append(skipped, fmt.Sprintf("line %d: unsupported rule type %s", lineNo, ruleType))
			continue
		}
		loaded++
	}
	return loaded, skipped, scanner.Err()
}

func normalizeDomain(raw string) string {
	d := strings.ToLower(strings.TrimSpace(raw))
	d = strings.TrimSuffix(d, ".")
	if d == "" || strings.ContainsAny(d, " /:\\@") {
		return ""
	}
	return d
}

// IsBlocked reports list blocking; Sift sends all rules as custom rules.
func (c *ruleChecker) IsBlocked(string) bool { return false }

// GetBlockReason returns the reason for a blocked domain.
func (c *ruleChecker) GetBlockReason(string) string { return "custom_block" }

// HasCustomRule returns 1 to block, 0 to allow, -1 for no rule.
func (c *ruleChecker) HasCustomRule(domain string) int {
	d := strings.ToLower(strings.TrimSuffix(domain, "."))
	c.mu.RLock()
	defer c.mu.RUnlock()

	if allow, ok := c.exact[d]; ok && !allow {
		return 0
	}
	if block, ok := c.exact[d]; ok && block {
		return 1
	}
	// Walk suffixes from the full name up to the last label pair.
	for i := 0; i < len(d); {
		if allow, ok := c.suffix[d[i:]]; ok {
			if !allow {
				return 0
			}
			return 1
		}
		next := strings.IndexByte(d[i:], '.')
		if next < 0 {
			break
		}
		i += next + 1
	}
	return -1
}

var _ tunnel.DomainChecker = (*ruleChecker)(nil)
