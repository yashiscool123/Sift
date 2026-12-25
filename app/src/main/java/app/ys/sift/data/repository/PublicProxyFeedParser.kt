package app.ys.sift.data.repository

import app.ys.shared.data.entities.VpnServerEntry
import app.ys.shared.utils.Base64Compat
import app.ys.shared.utils.ProxyLinkParser
import java.security.MessageDigest

object PublicProxyFeedParser {
    const val SOURCE = "public-proxy-feeds"
    const val MAX_ENTRIES_PER_FEED = 120

    val FEEDS = listOf(
        "morpheusadam v2ray-config mini" to
            "https://raw.githubusercontent.com/morpheusadam/v2ray-config/main/subs/bundles/mini.txt",
        "morpheusadam v2ray-config lite" to
            "https://raw.githubusercontent.com/morpheusadam/v2ray-config/main/subs/bundles/lite.txt",
        "lagzian SS-Collector reality" to
            "https://raw.githubusercontent.com/lagzian/SS-Collector/main/configs/psg/reality.txt",
        "AriyanMLZM github-v2ray-configs" to
            "https://raw.githubusercontent.com/AriyanMLZM/github-v2ray-configs/main/All/All_Configs_Sub.txt"
    )

    private val uriRegex = Regex(
        """(?:vless|vmess|trojan|ss|hysteria2|hy2|tuic)://[^\s"'<>]+""",
        RegexOption.IGNORE_CASE
    )
    private val countryRegex = Regex("""(?:^|[^A-Za-z])([A-Z]{2})(?:[^A-Za-z]|$)""")

    fun parse(body: String, feedName: String, feedUrl: String, nowMs: Long = System.currentTimeMillis()): List<VpnServerEntry> {
        if (body.isBlank()) return emptyList()
        var text = VpnSourceText.decodeHtml(body)
        if (!text.contains("://")) text = decodeBase64(text) ?: text
        val entries = LinkedHashMap<String, VpnServerEntry>()
        for (rawLine in text.lineSequence()) {
            val line = rawLine.trim()
            if (line.isEmpty() || line.startsWith("#")) continue
            for (match in uriRegex.findAll(line)) {
                val uri = match.value.trimEnd(',', ';', ')', ']')
                val profile = ProxyLinkParser.parse(uri).getOrNull() ?: continue
                if (profile.server.isBlank() || profile.port !in 1..65535) continue
                val id = "publicfeed:" + shortHash(uri)
                if (entries.containsKey(id)) continue
                val tag = profile.displayName.take(80)
                val code = countryFromTag(tag)
                entries[id] = VpnServerEntry(
                    id = id,
                    name = tag.ifBlank { "${profile.protocol.displayName} ${profile.server}:${profile.port}" },
                    provider = feedName,
                    application = "Public proxy feed",
                    country = code,
                    countryCode = code,
                    host = profile.server,
                    port = profile.port,
                    protocol = profile.protocol.value,
                    requiresAuth = false,
                    zeroLogging = false,
                    auditUrl = feedUrl,
                    isOnline = null,
                    lastCheckedMs = nowMs,
                    source = SOURCE,
                    notes = "$feedName · ${profile.protocol.displayName}",
                    proxyConfig = uri,
                    createdAt = nowMs,
                    updatedAt = nowMs
                )
                if (entries.size >= MAX_ENTRIES_PER_FEED) return entries.values.toList()
            }
        }
        return entries.values.toList()
    }

    private fun decodeBase64(input: String): String? {
        val clean = input.filterNot { it.isWhitespace() }
        if (clean.isEmpty()) return null
        return runCatching {
            String(Base64Compat.decode(clean), Charsets.UTF_8)
        }.getOrNull()?.takeIf { it.contains("://") }
    }

    private fun countryFromTag(tag: String): String {
        if (tag.isEmpty()) return ""
        val code = countryRegex.find(tag)?.groupValues?.getOrNull(1).orEmpty()
        return if (code in setOf("VPN", "TLS", "SS", "WS")) "" else code
    }

    private fun shortHash(value: String): String =
        MessageDigest.getInstance("SHA-256")
            .digest(value.toByteArray(Charsets.UTF_8))
            .take(8)
            .joinToString("") { "%02x".format(it) }
}
