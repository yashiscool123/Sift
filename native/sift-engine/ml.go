package main

import "strings"

// Port of shared/src/main/java/app/ys/shared/ml/MlDomainScorer.kt.
// Returns a lowercase category key and score, or ("", 0) when the domain is clean.

const (
	mlThresholdAds       = 45
	mlThresholdTelemetry = 45
	mlThresholdTracking  = 45
	mlThresholdPhishing  = 50
	mlThresholdDga       = 40
	mlMaxScore           = 90
)

type tokenWeight struct {
	token    string
	weight   int
	boundary bool
}

var mlAdsTokens = []tokenWeight{
	{"doubleclick", 55, false}, {"googlesyndication", 55, false}, {"googletagservices", 55, false},
	{"googleadservices", 55, false}, {"amazon-adsystem", 55, false}, {"adsystem", 50, false},
	{"adservice", 55, false}, {"adserver", 55, false}, {"adnxs", 55, false}, {"criteo", 55, false},
	{"taboola", 55, false}, {"outbrain", 55, false}, {"pubmatic", 55, false}, {"rubiconproject", 55, false},
	{"adsafeprotected", 55, false}, {"moatads", 55, false}, {"adform", 55, false}, {"openx", 55, true},
	{"advertising.com", 55, true}, {"advertising", 40, true}, {"advertise", 35, true},
	{"adsrvr", 55, false}, {"casalemedia", 55, false}, {"adroll", 55, false}, {"revcontent", 55, false},
	{"mgid", 55, true}, {"propellerads", 55, false}, {"popads", 55, false}, {"exoclick", 55, false},
	{"juicyads", 55, false}, {"bidvertiser", 55, false}, {"sharethrough", 55, false}, {"teads", 55, true},
	{"spotxchange", 55, false}, {"springserve", 55, false}, {"tremorhub", 55, false}, {"3lift", 55, false},
	{"indexww", 55, false}, {"33across", 55, false}, {"gumgum", 55, false}, {"smaato", 55, false},
	{"inmobi", 55, true}, {"applovin", 55, false}, {"unityads", 55, false}, {"admob", 55, false},
	{"ads", 45, true}, {"ad", 30, true},
}

var mlTelemetryTokens = []tokenWeight{
	{"telemetry", 55, false}, {"google-analytics", 55, false}, {"app-measurement", 55, false},
	{"firebaselogging", 50, false}, {"crashlytics", 55, false}, {"bugsnag", 55, false},
	{"datadog", 55, false}, {"newrelic", 55, false}, {"mixpanel", 55, false}, {"statcounter", 55, false},
	{"analytics", 50, true}, {"metrics", 45, true}, {"measurement", 35, true},
	{"sentry", 55, true}, {"amplitude", 55, true}, {"statsig", 55, false},
	{"matomo", 55, true}, {"piwik", 55, true}, {"countly", 55, true},
	{"beacon", 35, true}, {"posthog", 55, false}, {"logrocket", 55, false},
	{"heapanalytics", 55, false}, {"heap.io", 55, false}, {"segment.io", 55, false},
	{"hotjar", 55, false}, {"mouseflow", 55, false}, {"fullstory", 55, false},
	{"clarity.ms", 55, false}, {"nr-data", 55, false},
}

var mlTrackingTokens = []tokenWeight{
	{"scorecardresearch", 55, false}, {"clicktrack", 55, false}, {"yandex-metrika", 55, false},
	{"yandexmetrika", 55, false}, {"mc.yandex", 55, false}, {"quantserve", 55, false},
	{"connect.facebook", 55, false}, {"graph.facebook", 50, false}, {"pixel.facebook", 55, false},
	{"ct.pinterest", 55, false}, {"tr.snapchat", 55, false}, {"tracker", 35, false},
	{"tracking", 35, false}, {"track", 35, true}, {"pixel", 40, true},
	{"onesignal", 55, false}, {"pushwoosh", 55, false}, {"appsflyer", 55, false},
	{"kochava", 55, false}, {"branch.io", 55, false}, {"adjust.com", 55, false}, {"singular.net", 55, false},
}

var mlPhishingTokens = []tokenWeight{
	{"seedphrase", 40, false}, {"trustwallet", 35, false}, {"metamask", 35, false}, {"paypal", 35, false},
	{"appleid", 27, false}, {"googlesecure", 30, false}, {"microsoftonline", 28, false},
	{"icloud", 25, false}, {"iphone", 20, false}, {"google", 32, false}, {"microsoft", 32, false},
	{"apple", 22, false}, {"amazon", 25, false}, {"facebook", 25, false}, {"instagram", 25, false},
	{"whatsapp", 25, false}, {"netflix", 22, false}, {"coinbase", 25, false}, {"binance", 30, false},
	{"trezor", 30, false}, {"ledger", 25, false}, {"roblox", 28, false}, {"verify", 20, false},
	{"verification", 12, true}, {"business-partner", 30, false}, {"businesspartner", 30, false},
	{"wallet", 18, false}, {"banking", 18, true}, {"recover", 18, false}, {"password", 20, false},
	{"credential", 20, false}, {"unlock", 15, true}, {"confirm", 15, true},
	{"billing", 15, true}, {"invoice", 15, true}, {"payment", 12, true},
	{"signin", 15, false}, {"login", 15, false}, {"secure", 12, true},
	{"security", 12, true}, {"account", 12, true}, {"update", 8, true},
	{"support", 10, true}, {"clone", 10, true}, {"order", 8, true},
	{"airdrop", 15, true}, {"giveaway", 15, true}, {"bonus", 12, true},
	{"prize", 15, true}, {"claim", 10, true},
}

var mlOfficialBrandRoots = []string{
	"google.com", "google.co.uk", "google.de", "google.fr", "google.ca",
	"google.com.au", "google.co.jp", "google.co.in", "google.it", "google.es",
	"google.nl", "google.com.br", "google.com.mx", "microsoft.com",
	"microsoftonline.com", "live.com", "apple.com", "icloud.com", "paypal.com",
	"amazon.com", "amazon.co.uk", "amazon.de", "amazon.fr", "amazon.co.jp",
	"amazon.in", "facebook.com", "fb.com", "instagram.com", "whatsapp.com",
	"netflix.com", "coinbase.com", "binance.com", "trustwallet.com",
	"metamask.io", "ledger.com", "trezor.io", "roblox.com",
}

var mlSuspiciousTlds = []string{
	".tk", ".ml", ".ga", ".cf", ".gq", ".top", ".xyz", ".click", ".link",
	".work", ".buzz", ".icu", ".cam", ".rest", ".sbs", ".cfd", ".monster",
	".lol", ".pw", ".cc", ".su", ".zip", ".mov", ".quest", ".cyou", ".bond",
	".bar", ".beauty", ".hair", ".skin", ".autos", ".boats", ".party",
	".review", ".tattoo", ".fit", ".gdn", ".stream", ".download", ".racing",
	".win", ".loan", ".men", ".date", ".faith", ".cricket", ".science",
	".accountant", ".webcam", ".bid", ".trade", ".vip", ".help", ".center",
}

var mlCommonNext = [26]uint64{
	0x12eb94e, 0x1104810, 0x1a4d91, 0x104111, 0xaeb93d, 0x24111,
	0x20191, 0x4111, 0x2e787d, 0x0, 0x10, 0x1004919, 0xc111,
	0xc415d, 0x7ef82c, 0x24811, 0x100000, 0x10c7119, 0x1cc195,
	0x11e4191, 0xe2814, 0x110, 0x4191, 0x0, 0x4000, 0x0,
}

var mlFreeHostSuffixes = []string{
	"pages.dev", "workers.dev", "vercel.app", "netlify.app", "weebly.com",
	"blogspot.com", "github.io", "gitbook.io", "webflow.io", "typedream.app",
	"square.site", "mybluehost.me", "craftum.io", "wasmer.app", "framer.app",
	"weeblysite.com", "webly.site",
}

func matchesDomainOrSubdomain(host, domain string) bool {
	return host == domain || strings.HasSuffix(host, "."+domain)
}

func mlIsOfficialBrandHost(host string) bool {
	for _, root := range mlOfficialBrandRoots {
		if matchesDomainOrSubdomain(host, root) {
			return true
		}
	}
	return false
}

func mlIsFreeHost(host string) bool {
	for _, suffix := range mlFreeHostSuffixes {
		if matchesDomainOrSubdomain(host, suffix) {
			return true
		}
	}
	return false
}

func mlIsSuspiciousTld(host string) bool {
	for _, tld := range mlSuspiciousTlds {
		if strings.HasSuffix(host, tld) {
			return true
		}
	}
	return false
}

func mlIsBoundary(c byte) bool {
	return c == '.' || c == '-' || c == '_' || (c >= '0' && c <= '9')
}

func scoreTokens(host string, tokens []tokenWeight) int {
	score := 0
	for _, token := range tokens {
		if mlMatchesToken(host, token) {
			score += token.weight
		}
	}
	return score
}

func mlMatchesToken(host string, token tokenWeight) bool {
	if !token.boundary {
		return strings.Contains(host, token.token)
	}
	for start := 0; start <= len(host); {
		idx := strings.Index(host[start:], token.token)
		if idx < 0 {
			return false
		}
		index := start + idx
		end := index + len(token.token)
		start = index + 1
		if token.token == "ads" && end == len(host) && index > 0 && host[index-1] == '.' {
			continue
		}
		beforeOK := index == 0 || mlIsBoundary(host[index-1])
		afterOK := end == len(host) || mlIsBoundary(host[end]) ||
			(len(token.token) >= 4 && host[end] == 's' && (end+1 == len(host) || mlIsBoundary(host[end+1])))
		if beforeOK && afterOK {
			return true
		}
	}
	return false
}

func classifyDomain(host string) (string, int) {
	if len(host) < 4 || len(host) > 253 {
		return "", 0
	}
	lastDot := strings.LastIndexByte(host, '.')
	if lastDot <= 0 || lastDot == len(host)-1 {
		return "", 0
	}
	if isDigit(host[0]) && isDigit(host[lastDot+1]) {
		return "", 0
	}

	suspiciousTld := mlIsSuspiciousTld(host)
	punycode := strings.Contains(host, "xn--")

	dots, hyphens, digits := 0, 0, 0
	for i := 0; i < len(host); i++ {
		c := host[i]
		switch {
		case c == '.':
			dots++
		case c == '-':
			hyphens++
		case c >= '0' && c <= '9':
			digits++
		}
	}

	labelStart := 0
	if strings.HasPrefix(host, "www.") && strings.IndexByte(host[4:], '.') >= 0 {
		labelStart = 4
	}
	labelEnd := strings.IndexByte(host[labelStart:], '.')
	if labelEnd >= 0 {
		labelEnd += labelStart
	}
	if labelEnd <= labelStart {
		labelEnd = lastDot
	}
	letters, vowels, labelDigits, consonantRun, maxConsonantRun := 0, 0, 0, 0, 0
	var alphaMask uint64
	labelHyphens := 0
	hexOnly := true
	previousLetter := -1
	bigramPairs, bigramHits := 0, 0
	for i := labelStart; i < labelEnd; i++ {
		c := host[i]
		switch {
		case c >= 'a' && c <= 'z':
			idx := int(c - 'a')
			letters++
			alphaMask |= 1 << uint(idx)
			if c > 'f' {
				hexOnly = false
			}
			if previousLetter >= 0 {
				bigramPairs++
				if (mlCommonNext[previousLetter]>>uint(idx))&1 != 0 {
					bigramHits++
				}
			}
			previousLetter = idx
			if c == 'a' || c == 'e' || c == 'i' || c == 'o' || c == 'u' || c == 'y' {
				vowels++
				consonantRun = 0
			} else {
				consonantRun++
				if consonantRun > maxConsonantRun {
					maxConsonantRun = consonantRun
				}
			}
		case c >= '0' && c <= '9':
			labelDigits++
			consonantRun = 0
			previousLetter = -1
		default:
			if c == '-' {
				labelHyphens++
			} else {
				hexOnly = false
			}
			consonantRun = 0
			previousLetter = -1
		}
	}
	labelLength := labelEnd - labelStart

	ads := scoreTokens(host, mlAdsTokens)
	telemetry := scoreTokens(host, mlTelemetryTokens)
	tracking := scoreTokens(host, mlTrackingTokens)
	phishing := scoreTokens(host, mlPhishingTokens)
	dga := 0

	if phishing > 0 {
		if mlIsOfficialBrandHost(host) {
			phishing = 0
		} else {
			if punycode {
				phishing += 12
			}
			switch {
			case hyphens >= 3:
				phishing += 26
			case hyphens == 2:
				phishing += 18
			case hyphens == 1:
				phishing += 8
			}
			switch {
			case digits >= 3:
				phishing += 10
			case digits >= 2:
				phishing += 6
			}
			if dots >= 3 {
				phishing += 6
			}
			if suspiciousTld {
				phishing += 18
			}
			if mlIsFreeHost(host) {
				phishing += 18
			}
		}
	}

	if labelLength >= 12 && labelHyphens == 0 && !hexOnly && !punycode {
		switch {
		case labelLength >= 18:
			dga += 18
		case labelLength >= 14:
			dga += 12
		default:
			dga += 6
		}
		switch {
		case maxConsonantRun >= 9:
			dga += 28
		case maxConsonantRun >= 6:
			dga += 18
		case maxConsonantRun >= 4:
			dga += 8
		}
		if letters >= 8 {
			vowelRatio := vowels * 100
			if vowelRatio < letters*8 {
				dga += 24
			} else if vowelRatio < letters*15 {
				dga += 14
			}
			unique := popcount(alphaMask)
			if unique*100 > letters*92 {
				dga += 14
			} else if unique*100 > letters*80 {
				dga += 6
			}
		}
		if bigramPairs >= 4 {
			hitRatio := bigramHits * 100
			switch {
			case hitRatio < bigramPairs*15:
				dga += 36
			case hitRatio < bigramPairs*25:
				dga += 24
			case hitRatio < bigramPairs*35:
				dga += 12
			}
		}
		if labelDigits >= 6 && labelDigits*100 > labelLength*25 {
			dga += 20
		} else if labelDigits >= 4 && labelDigits*100 > labelLength*20 {
			dga += 10
		}
		if bigramPairs <= 1 && labelDigits >= 4 {
			dga += 14
		}
	}

	ads = minInt(ads, mlMaxScore)
	telemetry = minInt(telemetry, mlMaxScore)
	tracking = minInt(tracking, mlMaxScore)
	phishing = minInt(phishing, mlMaxScore)
	dga = minInt(dga, mlMaxScore)

	bestScore := 0
	bestCategory := ""
	if ads >= mlThresholdAds && ads > bestScore {
		bestScore, bestCategory = ads, "ads"
	}
	if telemetry >= mlThresholdTelemetry && telemetry > bestScore {
		bestScore, bestCategory = telemetry, "telemetry"
	}
	if tracking >= mlThresholdTracking && tracking > bestScore {
		bestScore, bestCategory = tracking, "tracking"
	}
	if phishing >= mlThresholdPhishing && phishing > bestScore {
		bestScore, bestCategory = phishing, "phishing"
	}
	if dga >= mlThresholdDga && dga > bestScore {
		bestScore, bestCategory = dga, "dga"
	}
	return bestCategory, bestScore
}

func isDigit(c byte) bool { return c >= '0' && c <= '9' }

func popcount(v uint64) int {
	count := 0
	for v != 0 {
		v &= v - 1
		count++
	}
	return count
}

func minInt(a, b int) int {
	if a < b {
		return a
	}
	return b
}
