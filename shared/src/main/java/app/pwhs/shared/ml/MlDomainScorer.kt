package app.pwhs.shared.ml

/**
 * Lexical scorer for domain names. No allocations on the hot path and no regex.
 * Returns a packed result: (score << 8) | category code, or 0.
 */
class MlDomainScorer {

    private class TokenWeight(val token: String, val weight: Int, val boundary: Boolean = false)

    companion object {
        private const val THRESHOLD_ADS = 45
        private const val THRESHOLD_TELEMETRY = 45
        private const val THRESHOLD_TRACKING = 45
        private const val THRESHOLD_PHISHING = 50
        private const val THRESHOLD_DGA = 40
        private const val MAX_SCORE = 90

        private val ADS_TOKENS = arrayOf(
            TokenWeight("doubleclick", 55),
            TokenWeight("googlesyndication", 55),
            TokenWeight("googletagservices", 55),
            TokenWeight("googleadservices", 55),
            TokenWeight("amazon-adsystem", 55),
            TokenWeight("adsystem", 50),
            TokenWeight("adservice", 55),
            TokenWeight("adserver", 55),
            TokenWeight("adnxs", 55),
            TokenWeight("criteo", 55),
            TokenWeight("taboola", 55),
            TokenWeight("outbrain", 55),
            TokenWeight("pubmatic", 55),
            TokenWeight("rubiconproject", 55),
            TokenWeight("adsafeprotected", 55),
            TokenWeight("moatads", 55),
            TokenWeight("adform", 55),
            TokenWeight("openx", 55, true),
            TokenWeight("advertising.com", 55, true),
            TokenWeight("advertising", 40, true),
            TokenWeight("advertise", 35, true),
            TokenWeight("adsrvr", 55),
            TokenWeight("casalemedia", 55),
            TokenWeight("adroll", 55),
            TokenWeight("revcontent", 55),
            TokenWeight("mgid", 55, true),
            TokenWeight("propellerads", 55),
            TokenWeight("popads", 55),
            TokenWeight("exoclick", 55),
            TokenWeight("juicyads", 55),
            TokenWeight("bidvertiser", 55),
            TokenWeight("sharethrough", 55),
            TokenWeight("teads", 55, true),
            TokenWeight("spotxchange", 55),
            TokenWeight("springserve", 55),
            TokenWeight("tremorhub", 55),
            TokenWeight("3lift", 55),
            TokenWeight("indexww", 55),
            TokenWeight("33across", 55),
            TokenWeight("gumgum", 55),
            TokenWeight("smaato", 55),
            TokenWeight("inmobi", 55, true),
            TokenWeight("applovin", 55),
            TokenWeight("unityads", 55),
            TokenWeight("admob", 55),
            TokenWeight("ads", 45, true),
            TokenWeight("ad", 30, true)
        )

        private val TELEMETRY_TOKENS = arrayOf(
            TokenWeight("telemetry", 55),
            TokenWeight("google-analytics", 55),
            TokenWeight("app-measurement", 55),
            TokenWeight("firebaselogging", 50),
            TokenWeight("crashlytics", 55),
            TokenWeight("bugsnag", 55),
            TokenWeight("datadog", 55),
            TokenWeight("newrelic", 55),
            TokenWeight("mixpanel", 55),
            TokenWeight("statcounter", 55),
            TokenWeight("analytics", 50, true),
            TokenWeight("metrics", 45, true),
            TokenWeight("measurement", 35, true),
            TokenWeight("sentry", 55, true),
            TokenWeight("amplitude", 55, true),
            TokenWeight("statsig", 55),
            TokenWeight("matomo", 55, true),
            TokenWeight("piwik", 55, true),
            TokenWeight("countly", 55, true),
            TokenWeight("beacon", 35, true),
            TokenWeight("posthog", 55),
            TokenWeight("logrocket", 55),
            TokenWeight("heapanalytics", 55),
            TokenWeight("heap.io", 55),
            TokenWeight("segment.io", 55),
            TokenWeight("hotjar", 55),
            TokenWeight("mouseflow", 55),
            TokenWeight("fullstory", 55),
            TokenWeight("clarity.ms", 55),
            TokenWeight("nr-data", 55)
        )

        private val TRACKING_TOKENS = arrayOf(
            TokenWeight("scorecardresearch", 55),
            TokenWeight("clicktrack", 55),
            TokenWeight("yandex-metrika", 55),
            TokenWeight("yandexmetrika", 55),
            TokenWeight("mc.yandex", 55),
            TokenWeight("quantserve", 55),
            TokenWeight("connect.facebook", 55),
            TokenWeight("graph.facebook", 50),
            TokenWeight("pixel.facebook", 55),
            TokenWeight("ct.pinterest", 55),
            TokenWeight("tr.snapchat", 55),
            TokenWeight("tracker", 35),
            TokenWeight("tracking", 35),
            TokenWeight("track", 35, true),
            TokenWeight("pixel", 40, true),
            TokenWeight("onesignal", 55),
            TokenWeight("pushwoosh", 55),
            TokenWeight("appsflyer", 55),
            TokenWeight("kochava", 55),
            TokenWeight("branch.io", 55),
            TokenWeight("adjust.com", 55),
            TokenWeight("singular.net", 55)
        )

        private val PHISHING_TOKENS = arrayOf(
            TokenWeight("seedphrase", 40),
            TokenWeight("trustwallet", 35),
            TokenWeight("metamask", 35),
            TokenWeight("paypal", 35),
            TokenWeight("appleid", 27),
            TokenWeight("googlesecure", 30),
            TokenWeight("microsoftonline", 28),
            TokenWeight("icloud", 25),
            TokenWeight("iphone", 20),
            TokenWeight("google", 32),
            TokenWeight("microsoft", 32),
            TokenWeight("apple", 22),
            TokenWeight("amazon", 25),
            TokenWeight("facebook", 25),
            TokenWeight("instagram", 25),
            TokenWeight("whatsapp", 25),
            TokenWeight("netflix", 22),
            TokenWeight("coinbase", 25),
            TokenWeight("binance", 30),
            TokenWeight("trezor", 30),
            TokenWeight("ledger", 25),
            TokenWeight("roblox", 28),
            TokenWeight("verify", 20),
            TokenWeight("verification", 12, true),
            TokenWeight("business-partner", 30),
            TokenWeight("businesspartner", 30),
            TokenWeight("wallet", 18),
            TokenWeight("banking", 18, true),
            TokenWeight("recover", 18),
            TokenWeight("password", 20),
            TokenWeight("credential", 20),
            TokenWeight("unlock", 15, true),
            TokenWeight("confirm", 15, true),
            TokenWeight("billing", 15, true),
            TokenWeight("invoice", 15, true),
            TokenWeight("payment", 12, true),
            TokenWeight("signin", 15),
            TokenWeight("login", 15),
            TokenWeight("secure", 12, true),
            TokenWeight("security", 12, true),
            TokenWeight("account", 12, true),
            TokenWeight("update", 8, true),
            TokenWeight("support", 10, true),
            TokenWeight("clone", 10, true),
            TokenWeight("order", 8, true),
            TokenWeight("airdrop", 15, true),
            TokenWeight("giveaway", 15, true),
            TokenWeight("bonus", 12, true),
            TokenWeight("prize", 15, true),
            TokenWeight("claim", 10, true)
        )

        private val OFFICIAL_BRAND_ROOTS = arrayOf(
            "google.com", "google.co.uk", "google.de", "google.fr", "google.ca",
            "google.com.au", "google.co.jp", "google.co.in", "google.it", "google.es",
            "google.nl", "google.com.br", "google.com.mx", "microsoft.com",
            "microsoftonline.com", "live.com", "apple.com", "icloud.com", "paypal.com",
            "amazon.com", "amazon.co.uk", "amazon.de", "amazon.fr", "amazon.co.jp",
            "amazon.in", "facebook.com", "fb.com", "instagram.com", "whatsapp.com",
            "netflix.com", "coinbase.com", "binance.com", "trustwallet.com",
            "metamask.io", "ledger.com", "trezor.io", "roblox.com"
        )

        private val SUSPICIOUS_TLDS = arrayOf(
            ".tk", ".ml", ".ga", ".cf", ".gq", ".top", ".xyz", ".click", ".link",
            ".work", ".buzz", ".icu", ".cam", ".rest", ".sbs", ".cfd", ".monster",
            ".lol", ".pw", ".cc", ".su", ".zip", ".mov", ".quest", ".cyou", ".bond",
            ".bar", ".beauty", ".hair", ".skin", ".autos", ".boats", ".party",
            ".review", ".tattoo", ".fit", ".gdn", ".stream", ".download", ".racing",
            ".win", ".loan", ".men", ".date", ".faith", ".cricket", ".science",
            ".accountant", ".webcam", ".bid", ".trade", ".vip", ".help", ".center"
        )

        private fun isOfficialBrandHost(host: String): Boolean {
            for (root in OFFICIAL_BRAND_ROOTS) {
                if (matchesDomainOrSubdomain(host, root)) return true
            }
            return false
        }

        private val COMMON_NEXT = longArrayOf(
            0x12eb94eL, 0x1104810L, 0x1a4d91L, 0x104111L, 0xaeb93dL, 0x24111L,
            0x20191L, 0x4111L, 0x2e787dL, 0x0L, 0x10L, 0x1004919L, 0xc111L,
            0xc415dL, 0x7ef82cL, 0x24811L, 0x100000L, 0x10c7119L, 0x1cc195L,
            0x11e4191L, 0xe2814L, 0x110L, 0x4191L, 0x0L, 0x4000L, 0x0L
        )

        private val FREE_HOST_SUFFIXES = arrayOf(
            "pages.dev", "workers.dev", "vercel.app", "netlify.app", "weebly.com",
            "blogspot.com", "github.io", "gitbook.io", "webflow.io", "typedream.app",
            "square.site", "mybluehost.me", "craftum.io", "wasmer.app", "framer.app",
            "weeblysite.com", "webly.site"
        )

        private fun isFreeHost(host: String): Boolean {
            for (suffix in FREE_HOST_SUFFIXES) {
                if (matchesDomainOrSubdomain(host, suffix)) return true
            }
            return false
        }

        private fun isSuspiciousTld(host: String): Boolean {
            for (tld in SUSPICIOUS_TLDS) {
                if (host.endsWith(tld)) return true
            }
            return false
        }

        private fun isBoundary(c: Char): Boolean =
            c == '.' || c == '-' || c == '_' || c in '0'..'9'
    }

    fun classify(host: String): Long {
        if (host.length < 4 || host.length > 253) return 0
        val lastDot = host.lastIndexOf('.')
        if (lastDot <= 0 || lastDot == host.length - 1) return 0
        if (host[0].isDigit() && host[lastDot + 1].isDigit()) return 0

        val suspiciousTld = isSuspiciousTld(host)
        val punycode = host.contains("xn--")

        var dots = 0
        var hyphens = 0
        var digits = 0
        for (i in host.indices) {
            when (host[i]) {
                '.' -> dots++
                '-' -> hyphens++
                in '0'..'9' -> digits++
            }
        }

        var labelStart = 0
        if (host.startsWith("www.") && host.indexOf('.', 4) > 4) labelStart = 4
        var labelEnd = host.indexOf('.', labelStart)
        if (labelEnd <= labelStart) labelEnd = lastDot
        var letters = 0
        var vowels = 0
        var labelDigits = 0
        var consonantRun = 0
        var maxConsonantRun = 0
        var alphaMask = 0L
        var labelHyphens = 0
        var hexOnly = true
        var previousLetter = -1
        var bigramPairs = 0
        var bigramHits = 0
        for (i in labelStart until labelEnd) {
            val c = host[i]
            when {
                c in 'a'..'z' -> {
                    val idx = c - 'a'
                    letters++
                    alphaMask = alphaMask or (1L shl idx)
                    if (c > 'f') hexOnly = false
                    if (previousLetter >= 0) {
                        bigramPairs++
                        if (((COMMON_NEXT[previousLetter] ushr idx) and 1L) != 0L) bigramHits++
                    }
                    previousLetter = idx
                    if (c == 'a' || c == 'e' || c == 'i' || c == 'o' || c == 'u' || c == 'y') {
                        vowels++
                        consonantRun = 0
                    } else {
                        consonantRun++
                        if (consonantRun > maxConsonantRun) maxConsonantRun = consonantRun
                    }
                }
                c in '0'..'9' -> {
                    labelDigits++
                    consonantRun = 0
                    previousLetter = -1
                }
                else -> {
                    if (c == '-') labelHyphens++ else hexOnly = false
                    consonantRun = 0
                    previousLetter = -1
                }
            }
        }
        val labelLength = labelEnd - labelStart

        var ads = scoreTokens(host, ADS_TOKENS)
        var telemetry = scoreTokens(host, TELEMETRY_TOKENS)
        var tracking = scoreTokens(host, TRACKING_TOKENS)
        var phishing = scoreTokens(host, PHISHING_TOKENS)
        var dga = 0

        if (phishing > 0) {
            if (isOfficialBrandHost(host)) {
                phishing = 0
            } else {
                if (punycode) phishing += 12
                phishing += when {
                    hyphens >= 3 -> 26
                    hyphens == 2 -> 18
                    hyphens == 1 -> 8
                    else -> 0
                }
                phishing += when {
                    digits >= 3 -> 10
                    digits >= 2 -> 6
                    else -> 0
                }
                if (dots >= 3) phishing += 6
                if (suspiciousTld) phishing += 18
                if (isFreeHost(host)) phishing += 18
            }
        }

        if (labelLength >= 12 && labelHyphens == 0 && !hexOnly && !punycode) {
            dga += when {
                labelLength >= 18 -> 18
                labelLength >= 14 -> 12
                else -> 6
            }
            dga += when {
                maxConsonantRun >= 9 -> 28
                maxConsonantRun >= 6 -> 18
                maxConsonantRun >= 4 -> 8
                else -> 0
            }
            if (letters >= 8) {
                val vowelRatio = vowels * 100
                dga += when {
                    vowelRatio < letters * 8 -> 24
                    vowelRatio < letters * 15 -> 14
                    else -> 0
                }
                val unique = java.lang.Long.bitCount(alphaMask)
                dga += when {
                    unique * 100 > letters * 92 -> 14
                    unique * 100 > letters * 80 -> 6
                    else -> 0
                }
            }
            if (bigramPairs >= 4) {
                val hitRatio = bigramHits * 100
                dga += when {
                    hitRatio < bigramPairs * 15 -> 36
                    hitRatio < bigramPairs * 25 -> 24
                    hitRatio < bigramPairs * 35 -> 12
                    else -> 0
                }
            }
            dga += when {
                labelDigits >= 6 && labelDigits * 100 > labelLength * 25 -> 20
                labelDigits >= 4 && labelDigits * 100 > labelLength * 20 -> 10
                else -> 0
            }
            if (bigramPairs <= 1 && labelDigits >= 4) dga += 14
        }

        ads = minOf(ads, MAX_SCORE)
        telemetry = minOf(telemetry, MAX_SCORE)
        tracking = minOf(tracking, MAX_SCORE)
        phishing = minOf(phishing, MAX_SCORE)
        dga = minOf(dga, MAX_SCORE)

        var bestScore = 0
        var bestCode = 0
        if (ads >= THRESHOLD_ADS && ads > bestScore) {
            bestScore = ads
            bestCode = MlCategory.ADS.code
        }
        if (telemetry >= THRESHOLD_TELEMETRY && telemetry > bestScore) {
            bestScore = telemetry
            bestCode = MlCategory.TELEMETRY.code
        }
        if (tracking >= THRESHOLD_TRACKING && tracking > bestScore) {
            bestScore = tracking
            bestCode = MlCategory.TRACKING.code
        }
        if (phishing >= THRESHOLD_PHISHING && phishing > bestScore) {
            bestScore = phishing
            bestCode = MlCategory.PHISHING.code
        }
        if (dga >= THRESHOLD_DGA && dga > bestScore) {
            bestScore = dga
            bestCode = MlCategory.DGA.code
        }
        if (bestCode == 0) return 0

        return (bestScore.toLong() shl 8) or bestCode.toLong()
    }

    private fun scoreTokens(host: String, tokens: Array<TokenWeight>): Int {
        var score = 0
        for (token in tokens) {
            if (matchesToken(host, token)) score += token.weight
        }
        return score
    }

    private fun matchesToken(host: String, token: TokenWeight): Boolean {
        if (!token.boundary) return host.contains(token.token)
        var index = host.indexOf(token.token)
        while (index >= 0) {
            val end = index + token.token.length
            if (token.token == "ads" && end == host.length && index > 0 && host[index - 1] == '.') {
                index = host.indexOf(token.token, index + 1)
                continue
            }
            val beforeOk = index == 0 || isBoundary(host[index - 1])
            val afterOk = end == host.length || isBoundary(host[end]) ||
                (token.token.length >= 4 && host[end] == 's' &&
                    (end + 1 == host.length || isBoundary(host[end + 1])))
            if (beforeOk && afterOk) return true
            index = host.indexOf(token.token, index + 1)
        }
        return false
    }
}
