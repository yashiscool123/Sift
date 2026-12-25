package app.ys.sift.data.repository

import app.ys.shared.data.entities.VpnServerEntry
import java.time.Instant
import kotlin.math.roundToInt

object PublicVpnListAllServersParser {
    const val ALL_SERVERS_URL = "https://publicvpnlist.com/all-servers/"
    const val SOURCE = "publicvpnlist.com/all-servers"
    const val MAX_PAGES = 60

    private val rowRegex = Regex("<tr\\b[^>]*>(.*?)</tr>", setOf(RegexOption.IGNORE_CASE, RegexOption.DOT_MATCHES_ALL))
    private val protocolRegex = Regex("pvl-protocol-label\">([^<]+)<")
    private val endpointRegex = Regex("<code>([^<]+)</code>")
    private val detailRegex = Regex("href=\"([^\"]*?/server/[^\"]+)\"")
    private val tokenRegex = Regex("/server/([^/?#]+)")
    private val countryRegex = Regex("vless-exit-country\">([^<]*)<")
    private val exitIpRegex = Regex("vless-exit-ip\">([^<]*)<")
    private val connectionTdRegex = Regex("<td\\s+data-label=\"Connection\"[^>]*>(.*?)</td>", setOf(RegexOption.IGNORE_CASE, RegexOption.DOT_MATCHES_ALL))
    private val strongRegex = Regex("<strong>(.*?)</strong>", setOf(RegexOption.IGNORE_CASE, RegexOption.DOT_MATCHES_ALL))
    private val spanRegex = Regex("<span>(.*?)</span>", setOf(RegexOption.IGNORE_CASE, RegexOption.DOT_MATCHES_ALL))
    private val performanceRegex = Regex("<small>(.*?)</small>\\s*<strong>(.*?)</strong>", setOf(RegexOption.IGNORE_CASE, RegexOption.DOT_MATCHES_ALL))
    private val timeRegex = Regex("<time[^>]*datetime=\"([^\"]+)\"", RegexOption.IGNORE_CASE)
    private val checksRegex = Regex("data-checks=\"([^\"]*)\"", RegexOption.IGNORE_CASE)
    private val successRegex = Regex("data-success=\"([^\"]*)\"", RegexOption.IGNORE_CASE)
    private val sourceTdRegex = Regex("<td\\s+data-label=\"Source\"[^>]*>(.*?)</td>", setOf(RegexOption.IGNORE_CASE, RegexOption.DOT_MATCHES_ALL))
    private val statusRegex = Regex("vless-status-badge\">([^<]+)<")
    private val pageRegex = Regex("Page\\s+\\d+\\s+of\\s+(\\d+)", RegexOption.IGNORE_CASE)

    fun extractTotalPages(html: String): Int =
        pageRegex.find(html)?.groupValues?.getOrNull(1)?.toIntOrNull()?.coerceIn(1, MAX_PAGES) ?: 1

    fun parse(html: String, nowMs: Long = System.currentTimeMillis()): List<VpnServerEntry> {
        val entries = LinkedHashMap<String, VpnServerEntry>()
        rowRegex.findAll(html).forEach { match ->
            val row = match.groupValues[1]
            val protocol = protocolRegex.find(row)?.groupValues?.getOrNull(1)?.trim()?.uppercase().orEmpty()
            if (protocol.isEmpty()) return@forEach
            val endpoint = VpnSourceText.cleanText(endpointRegex.find(row)?.groupValues?.getOrNull(1).orEmpty())
            val (host, port) = splitHostPort(endpoint) ?: return@forEach
            val detailHref = detailRegex.find(row)?.groupValues?.getOrNull(1)?.trim().orEmpty()
            val token = tokenRegex.find(detailHref)?.groupValues?.getOrNull(1)?.trim().orEmpty()
            if (token.isEmpty()) return@forEach
            val protocolLower = protocol.lowercase()
            val sourceName = VpnSourceText.cleanText(sourceTdRegex.find(row)?.groupValues?.getOrNull(1).orEmpty())
                .ifBlank { "PublicVPNList" }
            val country = VpnSourceText.cleanText(countryRegex.find(row)?.groupValues?.getOrNull(1).orEmpty())
                .removePrefix("Server:").trim()
            val exitIp = VpnSourceText.cleanText(exitIpRegex.find(row)?.groupValues?.getOrNull(1).orEmpty())
                .let { if (it == "—" || it == "-") "" else it }
            val connection = connectionTdRegex.find(row)?.groupValues?.getOrNull(1).orEmpty()
            val transport = VpnSourceText.cleanText(strongRegex.find(connection)?.groupValues?.getOrNull(1).orEmpty()).uppercase()
            val security = VpnSourceText.cleanText(spanRegex.find(connection)?.groupValues?.getOrNull(1).orEmpty()).uppercase()

            var speedMbps: Double? = null
            var latencyMs: Long? = null
            var handshakeMs: Long? = null
            performanceRegex.findAll(row).forEach { metric ->
                val label = VpnSourceText.cleanText(metric.groupValues[1]).lowercase()
                val number = VpnSourceText.parseNumber(VpnSourceText.cleanText(metric.groupValues[2]))
                if (label == "speed") speedMbps = number
                if (label in listOf("tunnel rtt", "https") && latencyMs == null && number != null) {
                    latencyMs = number.toLong()
                }
                if (label == "handshake" && handshakeMs == null && number != null) {
                    handshakeMs = number.toLong()
                }
            }
            val resolvedLatency = latencyMs ?: handshakeMs

            val checkedAt = parseTime(timeRegex.find(row)?.groupValues?.getOrNull(1)) ?: nowMs
            val checks = checksRegex.find(row)?.groupValues?.getOrNull(1)?.toIntOrNull() ?: 0
            val success = successRegex.find(row)?.groupValues?.getOrNull(1)?.toDoubleOrNull()
                ?.let { it.roundToInt().coerceIn(0, 100) }
            val status = VpnSourceText.cleanText(statusRegex.find(row)?.groupValues?.getOrNull(1).orEmpty())
            val detailUrl = resolveUrl(detailHref)
            val notes = buildList {
                add("#$token")
                add(protocol)
                if (transport.isNotBlank()) {
                    add(if (security.isNotBlank() && security != "UNKNOWN") "$transport/$security" else transport)
                }
                if (exitIp.isNotBlank()) add("Exit $exitIp")
                speedMbps?.let { if (it > 0) add("${VpnSourceText.trimNumber(it)} Mbps") }
                resolvedLatency?.let { if (it > 0) add("$it ms") }
                success?.let {
                    add(if (checks > 0) "$it% success ($checks checks)" else "$it% success")
                }
                if (status.isNotBlank()) add(status)
                add(sourceName)
            }.joinToString(" · ")

            val entry = VpnServerEntry(
                id = "publicvpnlist:$token",
                name = "${country.ifBlank { host }} #$token",
                provider = sourceName,
                application = "PublicVPNList (${displayName(protocolLower)})",
                country = country,
                countryCode = VpnSourceText.countryCodeForName(country),
                host = host,
                port = port,
                protocol = protocolLower,
                requiresAuth = false,
                zeroLogging = false,
                auditUrl = detailUrl,
                latencyMs = resolvedLatency,
                availabilityPercent = success,
                activeSessions = 0,
                isOnline = if (status.contains("OK", ignoreCase = true) || (checks > 0 && (success ?: 0) > 0)) true else null,
                lastCheckedMs = checkedAt,
                source = SOURCE,
                notes = notes,
                openVpnConfig = "",
                wireGuardConfig = "",
                createdAt = nowMs,
                updatedAt = nowMs
            )
            entries[entry.id] = entry
        }
        return entries.values.toList()
    }

    private fun splitHostPort(value: String): Pair<String, Int>? {
        val trimmed = value.trim()
        if (trimmed.startsWith("[")) {
            val close = trimmed.indexOf(']')
            if (close <= 1 || close + 1 >= trimmed.length || trimmed[close + 1] != ':') return null
            val host = trimmed.substring(1, close).trim()
            val port = trimmed.substring(close + 2).toIntOrNull() ?: return null
            return if (host.isNotEmpty() && port in 1..65535) host to port else null
        }
        val colon = trimmed.lastIndexOf(':')
        if (colon <= 0) return null
        val host = trimmed.substring(0, colon).trim()
        val port = trimmed.substring(colon + 1).trim().toIntOrNull() ?: return null
        return if (host.isNotEmpty() && port in 1..65535) host to port else null
    }

    private fun displayName(protocol: String): String = when (protocol) {
        "openvpn" -> "OpenVPN"
        "shadowsocks" -> "Shadowsocks"
        "vmess" -> "VMess"
        "vless" -> "VLESS"
        "trojan" -> "Trojan"
        "hysteria2" -> "Hysteria2"
        "wireguard" -> "WireGuard"
        "tuic" -> "TUIC"
        "ikev2" -> "IKEv2"
        else -> protocol.replaceFirstChar { it.uppercase() }
    }

    private fun resolveUrl(href: String): String {
        val trimmed = href.trim()
        if (trimmed.startsWith("http://", ignoreCase = true) || trimmed.startsWith("https://", ignoreCase = true)) return trimmed
        return PublicVpnListParser.HOME_URL.trimEnd('/') + "/" + trimmed.trimStart('/')
    }

    private fun parseTime(value: String?): Long? =
        value?.trim()?.takeIf { it.isNotBlank() }
            ?.let { runCatching { Instant.parse(it).toEpochMilli() }.getOrNull() }
}
