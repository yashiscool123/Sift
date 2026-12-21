using System.Security.Cryptography;

namespace Sift.Core.Browser;

/// <summary>Small, dependency-free identity protections used by the in-app browser.</summary>
public static class BrowserIdentityGuard
{
    private static readonly HashSet<string> TrackingParams = new(StringComparer.OrdinalIgnoreCase)
    {
        "fbclid", "gclid", "dclid", "gbraid", "wbraid", "msclkid", "yclid",
        "mc_eid", "mc_cid", "igshid", "_hsenc", "_hsmi", "mkt_tok", "twclid",
    };

    private static readonly string[] TrackingPrefixes = ["utm_", "pk_", "mtm_"];

    private static readonly string[] LanguageHeaders =
        ["en-US,en;q=0.9", "en-GB,en;q=0.8", "en-US,en;q=0.7", "en;q=0.9"];

    private static readonly (string Platform, string Chrome)[] Profiles =
    [
        ("Windows NT 10.0; Win64; x64", "131.0.0.0"),
        ("Windows NT 10.0; Win64; x64", "130.0.0.0"),
        ("Windows NT 10.0; Win64; x64", "129.0.0.0"),
        ("Windows NT 10.0; Win64; x64", "132.0.0.0"),
    ];

    private static readonly string SessionSalt = RandomNumberGenerator.GetInt32(int.MaxValue).ToString();
    private static readonly (string Platform, string Chrome) SessionProfile =
        Profiles[RandomNumberGenerator.GetInt32(Profiles.Length)];
    private static readonly string SessionUserAgent = BuildUserAgent(SessionProfile);
    private static readonly string SessionLanguage = LanguageHeaders[RandomNumberGenerator.GetInt32(LanguageHeaders.Length)];
    private static readonly string SessionChromeMajor = SessionProfile.Chrome.Split('.')[0];

    public static string AcceptLanguage => SessionLanguage;
    public static string SecChUa =>
        $"\"Chromium\";v=\"{SessionChromeMajor}\", \"Google Chrome\";v=\"{SessionChromeMajor}\", \"Not?A_Brand\";v=\"99\"";
    public static string SecChUaMobile => "?0";
    public static string SecChUaPlatform => "\"Windows\"";

    public static string UserAgent() => SessionUserAgent;

    public static bool IsTrackingParam(string name)
    {
        var key = name.Trim();
        return TrackingParams.Contains(key) || TrackingPrefixes.Any(p => key.StartsWith(p, StringComparison.OrdinalIgnoreCase));
    }

    public static string StripTrackingParams(string rawUrl)
    {
        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return rawUrl;
        var query = uri.Query.TrimStart('?');
        if (query.Length == 0) return rawUrl;
        var parts = query.Split('&', StringSplitOptions.RemoveEmptyEntries);
        var kept = parts.Where(p => !IsTrackingParam(p.Split('=', 2)[0])).ToArray();
        if (kept.Length == parts.Length) return rawUrl;
        var builder = new UriBuilder(uri) { Query = kept.Length == 0 ? string.Empty : string.Join('&', kept) };
        return builder.Uri.AbsoluteUri;
    }

    public static string NoiseScript()
    {
        var seed = RandomNumberGenerator.GetInt32(int.MaxValue);
        return $$"""
            (function(){
              if (window.__siftNoiseInstalled) return;
              window.__siftNoiseInstalled = true;
              var seed = {{seed}};
              function rnd(){ seed = (seed * 1664525 + 1013904223) | 0; return (seed >>> 0) / 4294967296; }
              try {
                var C = CanvasRenderingContext2D && CanvasRenderingContext2D.prototype;
                if (C && C.getImageData) {
                  var orig = C.getImageData;
                  C.getImageData = function(){
                    var data = orig.apply(this, arguments);
                    try {
                      if (data && data.data && data.data.length >= 4) {
                        var d = data.data;
                        for (var i = 0; i < d.length && i < 64; i += 4) {
                          d[i] = Math.max(0, Math.min(255, d[i] + Math.round((rnd() - 0.5) * 2)));
                        }
                      }
                    } catch(e) {}
                    return data;
                  };
                }
              } catch(e) {}
              try {
                var G = WebGLRenderingContext && WebGLRenderingContext.prototype;
                if (G && G.getParameter) {
                  var origG = G.getParameter;
                  G.getParameter = function(p){
                    if (p === 37445) return 'Sift-GPU';
                    if (p === 37446) return 'Sift-Renderer';
                    return origG.apply(this, arguments);
                  };
                }
              } catch(e) {}
              try {
                var A = AudioBuffer && AudioBuffer.prototype;
                if (A && A.getChannelData) {
                  var origA = A.getChannelData;
                  A.getChannelData = function(){
                    var arr = origA.apply(this, arguments);
                    try {
                      if (arr && arr.length > 0) arr[arr.length - 1] = arr[arr.length - 1] + (rnd() - 0.5) * 1e-6;
                    } catch(e) {}
                    return arr;
                  };
                }
              } catch(e) {}
            })();
            """;
    }

    private static string BuildUserAgent((string Platform, string Chrome) profile) =>
        $"Mozilla/5.0 ({profile.Platform}) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/{profile.Chrome} Safari/537.36";
}
