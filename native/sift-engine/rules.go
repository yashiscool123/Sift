package main

import (
	"bufio"
	"fmt"
	"os"
	"regexp"
	"strings"
	"sync"

	tunnel "github.com/nqmgaming/blockads-tunnel"
)

// ruleChecker is an in-memory DomainChecker backed by a rules file.
// Allow rules win over block rules and filter lists, matching Android behavior.
type ruleChecker struct {
	mu sync.RWMutex

	allowExact, blockExact   map[string]bool
	allowSuffix, blockSuffix map[string]bool
	allowKeywords            []string
	blockKeywords            []string
	allowWildcards           []*regexp.Regexp
	blockWildcards           []*regexp.Regexp
	allowRegex               []*regexp.Regexp
	blockRegex               []*regexp.Regexp
	mlDynamic                map[string]string
	mlExceptions             map[string]bool

	excludeLan bool
	mlEnabled  bool
	mlPaused   bool
	onML       func(domain, category string, score int, micros float64, blocked bool)
}

func newRuleChecker() *ruleChecker {
	return &ruleChecker{
		allowExact:   map[string]bool{},
		blockExact:   map[string]bool{},
		allowSuffix:  map[string]bool{},
		blockSuffix:  map[string]bool{},
		mlDynamic:    map[string]string{},
		mlExceptions: map[string]bool{},
		excludeLan:   false,
		mlEnabled:    false,
	}
}

// loadRules reads Sift rule lines. Accepted forms:
//
//	HOST,example.com,REJECT             exact block
//	HOST-SUFFIX,example.com,PASS        suffix allow (wins over block)
//	HOST-KEYWORD,ads,REJECT             keyword block or allow
//	DOMAIN-WILDCARD,*.ads.*.com,REJECT  wildcard (* and ?) block or allow
//	DOMAIN-REGEX,^ad[0-9]+\.com$,REJECT regex block or allow
//	ML,domain,ml_ads                    persisted ML dynamic rule
//	ML-EXCEPTION,domain,PASS            classifier exception (domain and subdomains)
//	example.com                         bare domain = suffix block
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
	scanner.Buffer(make([]byte, 0, 64*1024), 1024*1024)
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
			c.blockSuffix[domain] = true
			loaded++
			continue
		}
		if len(parts) != 3 {
			skipped = append(skipped, fmt.Sprintf("line %d: expected TYPE,param,POLICY", lineNo))
			continue
		}
		ruleType := strings.ToUpper(strings.TrimSpace(parts[0]))
		rawParam := strings.TrimSpace(parts[1])
		policy := strings.TrimSpace(parts[2])

		if ruleType == "ML-EXCEPTION" {
			domain := normalizeDomain(rawParam)
			if domain == "" {
				skipped = append(skipped, fmt.Sprintf("line %d: invalid domain", lineNo))
				continue
			}
			if strings.ToUpper(policy) != "PASS" && strings.ToUpper(policy) != "PASS-RULE" && strings.ToUpper(policy) != "DIRECT" && strings.ToUpper(policy) != "REJECT" {
				skipped = append(skipped, fmt.Sprintf("line %d: unsupported policy %s", lineNo, policy))
				continue
			}
			c.mlExceptions[domain] = true
			loaded++
			continue
		}
		if ruleType == "ML" {
			domain := normalizeDomain(rawParam)
			reason := strings.ToLower(policy)
			if domain == "" {
				skipped = append(skipped, fmt.Sprintf("line %d: invalid domain", lineNo))
				continue
			}
			if !strings.HasPrefix(reason, "ml_") {
				skipped = append(skipped, fmt.Sprintf("line %d: invalid ML reason %s", lineNo, policy))
				continue
			}
			c.mlDynamic[domain] = reason
			loaded++
			continue
		}

		domain := normalizeDomain(rawParam)
		upperPolicy := strings.ToUpper(policy)
		var allow bool
		switch upperPolicy {
		case "REJECT", "REJECT-DROP":
			allow = false
		case "PASS", "PASS-RULE", "DIRECT":
			allow = true
		default:
			skipped = append(skipped, fmt.Sprintf("line %d: unsupported policy %s", lineNo, policy))
			continue
		}

		switch ruleType {
		case "HOST", "DOMAIN":
			if domain == "" {
				skipped = append(skipped, fmt.Sprintf("line %d: invalid domain", lineNo))
				continue
			}
			if allow {
				c.allowExact[domain] = true
			} else {
				c.blockExact[domain] = true
			}
		case "HOST-SUFFIX", "DOMAIN-SUFFIX":
			if domain == "" {
				skipped = append(skipped, fmt.Sprintf("line %d: invalid domain", lineNo))
				continue
			}
			if allow {
				c.allowSuffix[domain] = true
			} else {
				c.blockSuffix[domain] = true
			}
		case "HOST-KEYWORD", "DOMAIN-KEYWORD":
			keyword := strings.ToLower(rawParam)
			if keyword == "" || strings.ContainsAny(keyword, " ,\t") {
				skipped = append(skipped, fmt.Sprintf("line %d: invalid keyword", lineNo))
				continue
			}
			if allow {
				c.allowKeywords = append(c.allowKeywords, keyword)
			} else {
				c.blockKeywords = append(c.blockKeywords, keyword)
			}
		case "DOMAIN-WILDCARD", "HOST-WILDCARD":
			pattern := strings.ToLower(rawParam)
			if pattern == "" {
				skipped = append(skipped, fmt.Sprintf("line %d: invalid wildcard", lineNo))
				continue
			}
			expr := "^" + strings.ReplaceAll(strings.ReplaceAll(regexp.QuoteMeta(pattern), `\*`, ".*"), `\?`, ".") + "$"
			re, err := regexp.Compile("(?i)" + expr)
			if err != nil {
				skipped = append(skipped, fmt.Sprintf("line %d: invalid wildcard", lineNo))
				continue
			}
			if allow {
				c.allowWildcards = append(c.allowWildcards, re)
			} else {
				c.blockWildcards = append(c.blockWildcards, re)
			}
		case "DOMAIN-REGEX", "HOST-REGEX":
			if rawParam == "" {
				skipped = append(skipped, fmt.Sprintf("line %d: empty regex", lineNo))
				continue
			}
			re, err := regexp.Compile("(?i)" + rawParam)
			if err != nil {
				skipped = append(skipped, fmt.Sprintf("line %d: invalid regex", lineNo))
				continue
			}
			if allow {
				c.allowRegex = append(c.allowRegex, re)
			} else {
				c.blockRegex = append(c.blockRegex, re)
			}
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
	if d == "" || strings.ContainsAny(d, " /:\\@,") {
		return ""
	}
	return d
}

func (c *ruleChecker) setExcludeLan(enabled bool) {
	c.mu.Lock()
	c.excludeLan = enabled
	c.mu.Unlock()
}

func (c *ruleChecker) setML(enabled, paused bool, onML func(domain, category string, score int, micros float64, blocked bool)) {
	c.mu.Lock()
	c.mlEnabled = enabled
	c.mlPaused = paused
	c.onML = onML
	c.mu.Unlock()
}

func isLanName(domain string) bool {
	if !strings.Contains(domain, ".") {
		return true
	}
	for _, suffix := range []string{".local", ".lan", ".internal", ".localdomain", ".home.arpa", ".home"} {
		if domain == suffix[1:] || strings.HasSuffix(domain, suffix) {
			return true
		}
	}
	return false
}

func suffixMatch(set map[string]bool, domain string) bool {
	if len(set) == 0 {
		return false
	}
	for i := 0; i < len(domain); {
		if set[domain[i:]] {
			return true
		}
		next := strings.IndexByte(domain[i:], '.')
		if next < 0 {
			break
		}
		i += next + 1
	}
	return false
}

func keywordMatch(keywords []string, domain string) bool {
	for _, keyword := range keywords {
		if strings.Contains(domain, keyword) {
			return true
		}
	}
	return false
}

func regexMatch(regexes []*regexp.Regexp, domain string) bool {
	for _, re := range regexes {
		if re.MatchString(domain) {
			return true
		}
	}
	return false
}

func (c *ruleChecker) matchesMLExceptionLocked(domain string) bool {
	if len(c.mlExceptions) == 0 {
		return false
	}
	return suffixMatch(c.mlExceptions, domain)
}

func (c *ruleChecker) allowedLocked(domain string) bool {
	if c.allowExact[domain] || suffixMatch(c.allowSuffix, domain) {
		return true
	}
	return keywordMatch(c.allowKeywords, domain) ||
		regexMatch(c.allowWildcards, domain) ||
		regexMatch(c.allowRegex, domain)
}

func (c *ruleChecker) blockReasonLocked(domain string) string {
	if c.blockExact[domain] || suffixMatch(c.blockSuffix, domain) {
		return "custom_block"
	}
	if keywordMatch(c.blockKeywords, domain) || regexMatch(c.blockWildcards, domain) || regexMatch(c.blockRegex, domain) {
		return "custom_block"
	}
	if reason, ok := c.mlDynamic[domain]; ok {
		return reason
	}
	return ""
}

// IsBlocked reports list blocking; Sift sends all rules as custom rules.
func (c *ruleChecker) IsBlocked(string) bool { return false }

// GetBlockReason returns the reason for a blocked domain.
func (c *ruleChecker) GetBlockReason(rawDomain string) string {
	d := strings.ToLower(strings.TrimSuffix(rawDomain, "."))
	c.mu.RLock()
	if c.excludeLan && isLanName(d) {
		c.mu.RUnlock()
		return "custom_block"
	}
	if c.allowedLocked(d) {
		c.mu.RUnlock()
		return ""
	}
	reason := c.blockReasonLocked(d)
	if reason != "" {
		c.mu.RUnlock()
		return reason
	}
	enabled, paused, exception := c.mlEnabled, c.mlPaused, c.matchesMLExceptionLocked(d)
	c.mu.RUnlock()
	if enabled && !paused && !exception {
		if category, _ := classifyDomain(d); category != "" {
			return "ml_" + category
		}
	}
	return "custom_block"
}

// HasCustomRule returns 1 to block, 0 to allow, -1 for no rule.
func (c *ruleChecker) HasCustomRule(rawDomain string) int {
	d := strings.ToLower(strings.TrimSuffix(rawDomain, "."))
	c.mu.RLock()
	if c.excludeLan && isLanName(d) {
		c.mu.RUnlock()
		return 0
	}
	if c.allowedLocked(d) {
		c.mu.RUnlock()
		return 0
	}
	if c.blockReasonLocked(d) != "" {
		c.mu.RUnlock()
		return 1
	}
	enabled, paused, exception := c.mlEnabled, c.mlPaused, c.matchesMLExceptionLocked(d)
	onML := c.onML
	c.mu.RUnlock()
	if !enabled || paused || exception {
		return -1
	}

	start := nowMicros()
	category, score := classifyDomain(d)
	elapsed := float64(nowMicros()-start) / 1000.0
	blocked := category != ""
	if onML != nil {
		onML(d, category, score, elapsed, blocked)
	}
	if blocked {
		return 1
	}
	return -1
}

var _ tunnel.DomainChecker = (*ruleChecker)(nil)
