package app.ys.sift.data.repository

import app.ys.shared.data.entities.VpnServerEntry
import app.ys.shared.utils.Base64Compat

/** Pure parsing and template helpers for downloadable catalog configs. */
internal object VpnCatalogConfigSupport {
    const val PUBLIC_VPN_LIST_BASE = "https://publicvpnlist.com"
    const val PUBLIC_VPN_LIST_TOKEN_URL = "https://publicvpnlist.com/get_token.php"
    const val PROXY_FREE_ONLY_OPENVPN_PORT = 443
    val VPN_GATE_URLS = listOf(
        "https://www.vpngate.net/api/iphone/",
        "https://vpngate.net/api/iphone/"
    )

    private val configLinkRegex = Regex(
        """href\s*=\s*["']([^"']*(?:protocols|vless)/download\.php\?[^"']+)["']""",
        RegexOption.IGNORE_CASE
    )
    private val proxyUriRegex = Regex(
        """(?:vless|vmess|trojan|ss|hysteria2|hy2|tuic)://[^\s"'<>]+""",
        RegexOption.IGNORE_CASE
    )
    private val numericIdRegex = Regex("""/(?:server|download)/(\d+)""")
    private val remoteLineRegex = Regex("""(?im)^\s*remote\s+\S+(?:\s+\d+)?\s*$""")
    private val protoLineRegex = Regex("""(?im)^\s*proto\s+\S+\s*$""")
    private val safeHostRegex = Regex("""^[A-Za-z0-9.:\-\[\]%]+$""")

    fun isProxyProtocol(protocol: String): Boolean =
        protocol.lowercase() in setOf("vless", "vmess", "trojan", "shadowsocks", "ss", "hysteria2", "hy2", "tuic")

    fun numericId(entry: VpnServerEntry): String? {
        val fromId = entry.id.substringAfter(':', "")
        if (fromId.isNotEmpty() && fromId.all(Char::isDigit)) return fromId
        return numericIdRegex.find(entry.auditUrl)?.groupValues?.getOrNull(1)
    }

    fun extractProxyConfigLink(html: String): String? {
        val raw = VpnSourceText.decodeHtml(configLinkRegex.find(html)?.groupValues?.getOrNull(1).orEmpty()).trim()
        if (raw.isEmpty()) return null
        if (raw.startsWith("http://", ignoreCase = true) || raw.startsWith("https://", ignoreCase = true)) return raw
        return PUBLIC_VPN_LIST_BASE + "/" + raw.trimStart('/')
    }

    fun extractProxyUri(text: String): String? {
        val trimmed = text.trim()
        if (trimmed.isEmpty()) return null
        return proxyUriRegex.find(trimmed)?.value?.trimEnd('#')
    }

    fun buildProxyFreeOnlyOpenVpnConfig(template: String, host: String, port: Int = PROXY_FREE_ONLY_OPENVPN_PORT): String {
        val safeHost = host.trim()
        require(safeHost.isNotEmpty() && safeHostRegex.matches(safeHost)) { "Invalid server host" }
        val body = template.replace("\r\n", "\n").replace('\r', '\n').trim()
        require(body.isNotEmpty()) { "Empty OpenVPN template" }
        val remoteLine = "remote $safeHost $port"
        var result = if (remoteLineRegex.containsMatchIn(body)) {
            remoteLineRegex.replaceFirst(body, remoteLine)
        } else {
            "$remoteLine\n$body"
        }
        result = if (protoLineRegex.containsMatchIn(result)) {
            protoLineRegex.replaceFirst(result, "proto tcp")
        } else {
            "proto tcp\n$result"
        }
        return result.trimEnd() + "\n"
    }

    fun decodeVpnGateConfig(line: String): String? {
        val trimmed = line.trim()
        if (trimmed.isEmpty() || trimmed.startsWith("#") || trimmed.startsWith("*")) return null
        val parts = trimmed.split(',', limit = 15)
        if (parts.size < 15) return null
        val encoded = parts[14].trim()
        if (encoded.isEmpty()) return null
        return runCatching {
            String(Base64Compat.decode(encoded), Charsets.UTF_8)
        }.getOrNull()?.takeIf { it.contains("remote ", ignoreCase = true) }
    }
}
