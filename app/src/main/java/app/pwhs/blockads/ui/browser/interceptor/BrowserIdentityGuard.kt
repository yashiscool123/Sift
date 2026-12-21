package app.pwhs.blockads.ui.browser.interceptor

import android.net.Uri
import android.webkit.WebView
import java.security.SecureRandom

/**
 * Identity protections for the in-app browser. All switches default on and
 * are updated from AppPreferences. The per-session salt keeps noise stable
 * for one site during a session but different across sessions.
 */
object BrowserIdentityGuard {

    @Volatile var stripTrackingEnabled: Boolean = true
    @Volatile var maskIdentityEnabled: Boolean = true
    @Volatile var fingerprintNoiseEnabled: Boolean = true

    private val sessionSalt: Int = SecureRandom().nextInt()

    private val trackingParams = setOf(
        "fbclid", "gclid", "dclid", "gbraid", "wbraid", "msclkid", "yclid",
        "mc_eid", "mc_cid", "igshid", "_hsenc", "_hsmi", "mkt_tok", "twclid"
    )
    private val trackingPrefixes = listOf("utm_", "pk_", "mtm_")

    private val deviceProfiles = listOf(
        "K" to "10",
        "Pixel 8" to "14",
        "SM-S918B" to "14",
        "SM-A546E" to "14",
        "Pixel 7" to "13"
    )
    private val locales = listOf("en-US,en;q=0.9", "en-GB,en;q=0.8", "en-US,en;q=0.7", "en;q=0.9")

    fun sanitizeUrl(rawUrl: String): String {
        if (!stripTrackingEnabled) return rawUrl
        val uri = runCatching { Uri.parse(rawUrl) }.getOrNull() ?: return rawUrl
        if (uri.scheme?.lowercase() !in listOf("http", "https")) return rawUrl
        val query = uri.encodedQuery ?: return rawUrl
        if (query.isEmpty()) return rawUrl
        val kept = query.split('&').filterNot { part ->
            val key = part.substringBefore('=').lowercase()
            key in trackingParams || trackingPrefixes.any { key.startsWith(it) }
        }
        if (kept.size == query.split('&').size) return rawUrl
        return uri.buildUpon().encodedQuery(kept.joinToString("&").ifEmpty { null }).build().toString()
    }

    fun userAgentForHost(baseUserAgent: String, host: String): String {
        if (!maskIdentityEnabled) return baseUserAgent
        val chrome = Regex("Chrome/(\\d+)").find(baseUserAgent)?.groupValues?.getOrNull(1) ?: "128"
        val profile = deviceProfiles[seedFor(host) % deviceProfiles.size]
        return "Mozilla/5.0 (Linux; Android ${profile.second}; ${profile.first}) AppleWebKit/537.36 " +
            "(KHTML, like Gecko) Chrome/$chrome.0.0.0 Mobile Safari/537.36"
    }

    fun headersForHost(host: String): Map<String, String> {
        if (!maskIdentityEnabled) return emptyMap()
        val seed = seedFor(host)
        val profile = deviceProfiles[seed % deviceProfiles.size]
        val androidVersion = profile.second
        val chromeMajor = 120 + (seed % 12)
        val platform = "Android $androidVersion"
        val brand = when (profile.first) {
            "Pixel 8", "Pixel 7" -> "\"Chromium\";v=\"$chromeMajor\", \"Google Chrome\";v=\"$chromeMajor\", \"Not?A_Brand\";v=\"99\""
            "SM-S918B", "SM-A546E" -> "\"Chromium\";v=\"$chromeMajor\", \"Google Chrome\";v=\"$chromeMajor\", \"Not?A_Brand\";v=\"99\""
            else -> "\"Chromium\";v=\"$chromeMajor\", \"Not?A_Brand\";v=\"99\""
        }
        return mapOf(
            "Accept-Language" to locales[seed % locales.size],
            "sec-ch-ua" to brand,
            "sec-ch-ua-mobile" to "?1",
            "sec-ch-ua-platform" to "\"$platform\""
        )
    }

    fun noiseScript(host: String): String {
        if (!fingerprintNoiseEnabled) return ""
        val seed = seedFor(host)
        return """
            (function(){
              if (window.__siftNoiseInstalled) return;
              window.__siftNoiseInstalled = true;
              var seed = $seed;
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
        """.trimIndent()
    }

    fun injectNoise(view: WebView?, url: String?) {
        if (!fingerprintNoiseEnabled || view == null) return
        val host = runCatching { Uri.parse(url ?: "").host }.getOrNull().orEmpty()
        val script = noiseScript(host)
        if (script.isNotEmpty()) view.evaluateJavascript(script, null)
    }

    private fun seedFor(host: String): Int =
        (host.lowercase() + "|" + sessionSalt).hashCode() and 0x7fffffff
}

/** Sanitizes the URL, applies a per-site identity, and loads it in the WebView. */
fun WebView.loadIdentitySafe(rawUrl: String) {
    val url = BrowserIdentityGuard.sanitizeUrl(rawUrl)
    val host = runCatching { Uri.parse(url).host }.getOrNull().orEmpty()
    settings.userAgentString = BrowserIdentityGuard.userAgentForHost(settings.userAgentString, host)
    loadUrl(url, BrowserIdentityGuard.headersForHost(host))
}
