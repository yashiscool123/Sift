using System.Numerics;

namespace Sift.Core.Ml;

/// <summary>Port of shared MlDomainScorer.kt: lexical domain scoring with no regex.</summary>
public static class MlDomainScorer
{
    public const int ThresholdAds = 45;
    public const int ThresholdTelemetry = 45;
    public const int ThresholdTracking = 45;
    public const int ThresholdPhishing = 50;
    public const int ThresholdDga = 40;
    public const int MaxScore = 90;

    private readonly record struct TokenWeight(string Token, int Weight, bool Boundary = false);

    private static readonly TokenWeight[] AdsTokens =
    [
        new("doubleclick", 55), new("googlesyndication", 55), new("googletagservices", 55),
        new("googleadservices", 55), new("amazon-adsystem", 55), new("adsystem", 50),
        new("adservice", 55), new("adserver", 55), new("adnxs", 55), new("criteo", 55),
        new("taboola", 55), new("outbrain", 55), new("pubmatic", 55), new("rubiconproject", 55),
        new("adsafeprotected", 55), new("moatads", 55), new("adform", 55), new("openx", 55, true),
        new("advertising.com", 55, true), new("advertising", 40, true), new("advertise", 35, true),
        new("adsrvr", 55), new("casalemedia", 55), new("adroll", 55), new("revcontent", 55),
        new("mgid", 55, true), new("propellerads", 55), new("popads", 55), new("exoclick", 55),
        new("juicyads", 55), new("bidvertiser", 55), new("sharethrough", 55), new("teads", 55, true),
        new("spotxchange", 55), new("springserve", 55), new("tremorhub", 55), new("3lift", 55),
        new("indexww", 55), new("33across", 55), new("gumgum", 55), new("smaato", 55),
        new("inmobi", 55, true), new("applovin", 55), new("unityads", 55), new("admob", 55),
        new("ads", 45, true), new("ad", 30, true),
    ];

    private static readonly TokenWeight[] TelemetryTokens =
    [
        new("telemetry", 55), new("google-analytics", 55), new("app-measurement", 55),
        new("firebaselogging", 50), new("crashlytics", 55), new("bugsnag", 55),
        new("datadog", 55), new("newrelic", 55), new("mixpanel", 55), new("statcounter", 55),
        new("analytics", 50, true), new("metrics", 45, true), new("measurement", 35, true),
        new("sentry", 55, true), new("amplitude", 55, true), new("statsig", 55),
        new("matomo", 55, true), new("piwik", 55, true), new("countly", 55, true),
        new("beacon", 35, true), new("posthog", 55), new("logrocket", 55),
        new("heapanalytics", 55), new("heap.io", 55), new("segment.io", 55),
        new("hotjar", 55), new("mouseflow", 55), new("fullstory", 55),
        new("clarity.ms", 55), new("nr-data", 55),
    ];

    private static readonly TokenWeight[] TrackingTokens =
    [
        new("scorecardresearch", 55), new("clicktrack", 55), new("yandex-metrika", 55),
        new("yandexmetrika", 55), new("mc.yandex", 55), new("quantserve", 55),
        new("connect.facebook", 55), new("graph.facebook", 50), new("pixel.facebook", 55),
        new("ct.pinterest", 55), new("tr.snapchat", 55), new("tracker", 35),
        new("tracking", 35), new("track", 35, true), new("pixel", 40, true),
        new("onesignal", 55), new("pushwoosh", 55), new("appsflyer", 55),
        new("kochava", 55), new("branch.io", 55), new("adjust.com", 55), new("singular.net", 55),
    ];

    private static readonly TokenWeight[] PhishingTokens =
    [
        new("seedphrase", 40), new("trustwallet", 35), new("metamask", 35), new("paypal", 35),
        new("appleid", 27), new("googlesecure", 30), new("microsoftonline", 28),
        new("icloud", 25), new("iphone", 20), new("google", 32), new("microsoft", 32),
        new("apple", 22), new("amazon", 25), new("facebook", 25), new("instagram", 25),
        new("whatsapp", 25), new("netflix", 22), new("coinbase", 25), new("binance", 30),
        new("trezor", 30), new("ledger", 25), new("roblox", 28), new("verify", 20),
        new("verification", 12, true), new("business-partner", 30), new("businesspartner", 30),
        new("wallet", 18), new("banking", 18, true), new("recover", 18), new("password", 20),
        new("credential", 20), new("unlock", 15, true), new("confirm", 15, true),
        new("billing", 15, true), new("invoice", 15, true), new("payment", 12, true),
        new("signin", 15), new("login", 15), new("secure", 12, true),
        new("security", 12, true), new("account", 12, true), new("update", 8, true),
        new("support", 10, true), new("clone", 10, true), new("order", 8, true),
        new("airdrop", 15, true), new("giveaway", 15, true), new("bonus", 12, true),
        new("prize", 15, true), new("claim", 10, true),
    ];

    private static readonly string[] OfficialBrandRoots =
    [
        "google.com", "google.co.uk", "google.de", "google.fr", "google.ca",
        "google.com.au", "google.co.jp", "google.co.in", "google.it", "google.es",
        "google.nl", "google.com.br", "google.com.mx", "microsoft.com",
        "microsoftonline.com", "live.com", "apple.com", "icloud.com", "paypal.com",
        "amazon.com", "amazon.co.uk", "amazon.de", "amazon.fr", "amazon.co.jp",
        "amazon.in", "facebook.com", "fb.com", "instagram.com", "whatsapp.com",
        "netflix.com", "coinbase.com", "binance.com", "trustwallet.com",
        "metamask.io", "ledger.com", "trezor.io", "roblox.com",
    ];

    private static readonly string[] SuspiciousTlds =
    [
        ".tk", ".ml", ".ga", ".cf", ".gq", ".top", ".xyz", ".click", ".link",
        ".work", ".buzz", ".icu", ".cam", ".rest", ".sbs", ".cfd", ".monster",
        ".lol", ".pw", ".cc", ".su", ".zip", ".mov", ".quest", ".cyou", ".bond",
        ".bar", ".beauty", ".hair", ".skin", ".autos", ".boats", ".party",
        ".review", ".tattoo", ".fit", ".gdn", ".stream", ".download", ".racing",
        ".win", ".loan", ".men", ".date", ".faith", ".cricket", ".science",
        ".accountant", ".webcam", ".bid", ".trade", ".vip", ".help", ".center",
    ];

    private static readonly long[] CommonNext =
    [
        0x12eb94eL, 0x1104810L, 0x1a4d91L, 0x104111L, 0xaeb93dL, 0x24111L,
        0x20191L, 0x4111L, 0x2e787dL, 0x0L, 0x10L, 0x1004919L, 0xc111L,
        0xc415dL, 0x7ef82cL, 0x24811L, 0x100000L, 0x10c7119L, 0x1cc195L,
        0x11e4191L, 0xe2814L, 0x110L, 0x4191L, 0x0L, 0x4000L, 0x0L,
    ];

    private static readonly string[] FreeHostSuffixes =
    [
        "pages.dev", "workers.dev", "vercel.app", "netlify.app", "weebly.com",
        "blogspot.com", "github.io", "gitbook.io", "webflow.io", "typedream.app",
        "square.site", "mybluehost.me", "craftum.io", "wasmer.app", "framer.app",
        "weeblysite.com", "webly.site",
    ];

    private static bool MatchesDomainOrSubdomain(string host, string domain) =>
        host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
        host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);

    private static bool IsOfficialBrandHost(string host) => OfficialBrandRoots.Any(r => MatchesDomainOrSubdomain(host, r));
    private static bool IsFreeHost(string host) => FreeHostSuffixes.Any(s => MatchesDomainOrSubdomain(host, s));
    private static bool IsSuspiciousTld(string host) => SuspiciousTlds.Any(t => host.EndsWith(t, StringComparison.Ordinal));
    private static bool IsBoundary(char c) => c is '.' or '-' or '_' or (>= '0' and <= '9');

    public static long Classify(string host)
    {
        if (host.Length < 4 || host.Length > 253) return 0;
        var lastDot = host.LastIndexOf('.');
        if (lastDot <= 0 || lastDot == host.Length - 1) return 0;
        if (char.IsDigit(host[0]) && char.IsDigit(host[lastDot + 1])) return 0;

        var suspiciousTld = IsSuspiciousTld(host);
        var punycode = host.Contains("xn--", StringComparison.Ordinal);

        var dots = 0;
        var hyphens = 0;
        var digits = 0;
        foreach (var c in host)
        {
            if (c == '.') dots++;
            else if (c == '-') hyphens++;
            else if (c is >= '0' and <= '9') digits++;
        }

        var labelStart = 0;
        if (host.StartsWith("www.", StringComparison.Ordinal) && host.IndexOf('.', 4) > 4) labelStart = 4;
        var labelEnd = host.IndexOf('.', labelStart);
        if (labelEnd <= labelStart) labelEnd = lastDot;
        var letters = 0;
        var vowels = 0;
        var labelDigits = 0;
        var consonantRun = 0;
        var maxConsonantRun = 0;
        long alphaMask = 0;
        var labelHyphens = 0;
        var hexOnly = true;
        var previousLetter = -1;
        var bigramPairs = 0;
        var bigramHits = 0;
        for (var i = labelStart; i < labelEnd; i++)
        {
            var c = host[i];
            if (c is >= 'a' and <= 'z')
            {
                var idx = c - 'a';
                letters++;
                alphaMask |= 1L << idx;
                if (c > 'f') hexOnly = false;
                if (previousLetter >= 0)
                {
                    bigramPairs++;
                    if (((CommonNext[previousLetter] >> idx) & 1L) != 0L) bigramHits++;
                }
                previousLetter = idx;
                if (c is 'a' or 'e' or 'i' or 'o' or 'u' or 'y')
                {
                    vowels++;
                    consonantRun = 0;
                }
                else
                {
                    consonantRun++;
                    if (consonantRun > maxConsonantRun) maxConsonantRun = consonantRun;
                }
            }
            else if (c is >= '0' and <= '9')
            {
                labelDigits++;
                consonantRun = 0;
                previousLetter = -1;
            }
            else
            {
                if (c == '-') labelHyphens++; else hexOnly = false;
                consonantRun = 0;
                previousLetter = -1;
            }
        }
        var labelLength = labelEnd - labelStart;

        var ads = ScoreTokens(host, AdsTokens);
        var telemetry = ScoreTokens(host, TelemetryTokens);
        var tracking = ScoreTokens(host, TrackingTokens);
        var phishing = ScoreTokens(host, PhishingTokens);
        var dga = 0;

        if (phishing > 0)
        {
            if (IsOfficialBrandHost(host))
            {
                phishing = 0;
            }
            else
            {
                if (punycode) phishing += 12;
                phishing += hyphens switch { >= 3 => 26, 2 => 18, 1 => 8, _ => 0 };
                phishing += digits switch { >= 3 => 10, 2 => 6, _ => 0 };
                if (dots >= 3) phishing += 6;
                if (suspiciousTld) phishing += 18;
                if (IsFreeHost(host)) phishing += 18;
            }
        }

        if (labelLength >= 12 && labelHyphens == 0 && !hexOnly && !punycode)
        {
            dga += labelLength switch { >= 18 => 18, >= 14 => 12, _ => 6 };
            dga += maxConsonantRun switch { >= 9 => 28, >= 6 => 18, >= 4 => 8, _ => 0 };
            if (letters >= 8)
            {
                var vowelRatio = vowels * 100;
                dga += vowelRatio < letters * 8 ? 24 : vowelRatio < letters * 15 ? 14 : 0;
                var unique = BitOperations.PopCount((ulong)alphaMask);
                dga += unique * 100 > letters * 92 ? 14 : unique * 100 > letters * 80 ? 6 : 0;
            }
            if (bigramPairs >= 4)
            {
                var hitRatio = bigramHits * 100;
                dga += hitRatio < bigramPairs * 15 ? 36
                    : hitRatio < bigramPairs * 25 ? 24
                    : hitRatio < bigramPairs * 35 ? 12 : 0;
            }
            dga += labelDigits >= 6 && labelDigits * 100 > labelLength * 25 ? 20
                : labelDigits >= 4 && labelDigits * 100 > labelLength * 20 ? 10 : 0;
            if (bigramPairs <= 1 && labelDigits >= 4) dga += 14;
        }

        ads = Math.Min(ads, MaxScore);
        telemetry = Math.Min(telemetry, MaxScore);
        tracking = Math.Min(tracking, MaxScore);
        phishing = Math.Min(phishing, MaxScore);
        dga = Math.Min(dga, MaxScore);

        var bestScore = 0;
        var bestCode = 0;
        if (ads >= ThresholdAds && ads > bestScore) { bestScore = ads; bestCode = 1; }
        if (telemetry >= ThresholdTelemetry && telemetry > bestScore) { bestScore = telemetry; bestCode = 2; }
        if (tracking >= ThresholdTracking && tracking > bestScore) { bestScore = tracking; bestCode = 3; }
        if (phishing >= ThresholdPhishing && phishing > bestScore) { bestScore = phishing; bestCode = 4; }
        if (dga >= ThresholdDga && dga > bestScore) { bestScore = dga; bestCode = 5; }
        if (bestCode == 0) return 0;
        return ((long)bestScore << 8) | (uint)bestCode;
    }

    public static string CategoryFromCode(int code) => code switch
    {
        1 => "ads",
        2 => "telemetry",
        3 => "tracking",
        4 => "phishing",
        5 => "dga",
        _ => "",
    };

    public static string CodeFromCategory(string? value)
    {
        var key = (value ?? "").Trim().ToLowerInvariant();
        return key switch
        {
            "ads" or "ad" => "ads",
            "telemetry" => "telemetry",
            "tracking" => "tracking",
            "phishing" => "phishing",
            "dga" => "dga",
            _ => key,
        };
    }

    public static string CategoryLabel(string? category)
    {
        var key = CodeFromCategory(category);
        return key switch
        {
            "ads" => "Ads",
            "telemetry" => "Telemetry",
            "tracking" => "Tracking",
            "phishing" => "Phishing",
            "dga" => "DGA",
            _ => category ?? "",
        };
    }

    public static bool TryClassify(string domain, out string categoryKey, out int score)
    {
        var host = (domain ?? "").Trim().ToLowerInvariant().TrimEnd('.');
        var packed = Classify(host);
        if (packed == 0)
        {
            categoryKey = "";
            score = 0;
            return false;
        }
        score = (int)(packed >> 8);
        categoryKey = CategoryFromCode((int)(packed & 0xFF));
        return categoryKey.Length > 0;
    }

    private static int ScoreTokens(string host, TokenWeight[] tokens)
    {
        var score = 0;
        foreach (var token in tokens)
            if (MatchesToken(host, token)) score += token.Weight;
        return score;
    }

    private static bool MatchesToken(string host, TokenWeight token)
    {
        if (!token.Boundary) return host.Contains(token.Token, StringComparison.Ordinal);
        var index = host.IndexOf(token.Token, StringComparison.Ordinal);
        while (index >= 0)
        {
            var end = index + token.Token.Length;
            if (token.Token == "ads" && end == host.Length && index > 0 && host[index - 1] == '.')
            {
                index = host.IndexOf(token.Token, index + 1, StringComparison.Ordinal);
                continue;
            }
            var beforeOk = index == 0 || IsBoundary(host[index - 1]);
            var afterOk = end == host.Length || IsBoundary(host[end]) ||
                (token.Token.Length >= 4 && host[end] == 's' &&
                    (end + 1 == host.Length || IsBoundary(host[end + 1])));
            if (beforeOk && afterOk) return true;
            index = host.IndexOf(token.Token, index + 1, StringComparison.Ordinal);
        }
        return false;
    }
}
