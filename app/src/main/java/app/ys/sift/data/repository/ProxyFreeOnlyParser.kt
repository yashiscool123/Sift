package app.ys.sift.data.repository

import app.ys.shared.data.entities.VpnServerEntry
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json

object ProxyFreeOnlyParser {
    const val HOME_URL = "https://proxyfreeonly.com/free-vpn-list"
    const val SOURCE = "proxyfreeonly.com"
    const val APPLICATION = "ProxyFreeOnly (VPN Gate)"
    const val MAX_PAGES = 60

    private val json = Json {
        ignoreUnknownKeys = true
        isLenient = true
        coerceInputValues = true
    }
    private val nextDataRegex = Regex(
        "<script[^>]*id=[\"']__NEXT_DATA__[\"'][^>]*>(.*?)</script>",
        setOf(RegexOption.IGNORE_CASE, RegexOption.DOT_MATCHES_ALL)
    )

    data class PageResult(val entries: List<VpnServerEntry>, val totalPages: Int)

    fun extractNextData(html: String): String? =
        nextDataRegex.find(html)?.groupValues?.getOrNull(1)?.trim()?.takeIf { it.isNotEmpty() }

    fun parsePage(html: String, nowMs: Long = System.currentTimeMillis()): PageResult {
        val payload = extractNextData(html) ?: return PageResult(emptyList(), 1)
        val data = runCatching { json.decodeFromString<NextData>(payload) }.getOrNull()
            ?: return PageResult(emptyList(), 1)
        val page = data.props?.pageProps ?: return PageResult(emptyList(), 1)
        val entries = page.vpnList.mapNotNull { row -> toEntry(row, nowMs) }.distinctBy { it.id }
        return PageResult(entries, page.totalPages.coerceIn(1, MAX_PAGES))
    }

    private fun toEntry(row: Row, nowMs: Long): VpnServerEntry? {
        val ip = row.ip.trim()
        val host = row.host.trim().ifBlank { ip }
        if (host.isBlank()) return null
        val countryName = row.country?.name?.trim().orEmpty().ifBlank { row.country?.countryCode?.trim().orEmpty() }
        val countryCode = row.country?.countryCode?.trim().orEmpty().uppercase().take(2)
        val latencyMs = VpnSourceText.parseMillis(row.latency) ?: VpnSourceText.parseMillis(row.speed)
        val uptime = row.upTime?.coerceIn(0, 100)
        val notes = buildList {
            add("Host $host")
            if (ip.isNotBlank() && ip != host) add("IP $ip")
            if (row.username.isNotBlank() || row.password.isNotBlank()) {
                add("Login ${row.username.ifBlank { "-" }} / ${row.password.ifBlank { "-" }}")
            }
            if (row.speed.isNotBlank()) add("Load ${row.speed.trim()}")
            if (row.latency.isNotBlank()) add("Latency ${row.latency.trim()}")
            uptime?.let { add("Uptime $it%") }
            if (row.updatedAt.isNotBlank()) add("Updated ${row.updatedAt.trim()}")
        }.joinToString(" · ")
        return VpnServerEntry(
            id = "proxyfreeonly:${host.lowercase()}",
            name = "${countryName.ifBlank { "VPN" }} #${ip.ifBlank { host }}",
            provider = "ProxyFreeOnly",
            application = APPLICATION,
            country = countryName,
            countryCode = countryCode,
            host = host,
            port = VpnCatalogConfigSupport.PROXY_FREE_ONLY_OPENVPN_PORT,
            protocol = "openvpn",
            requiresAuth = row.username.isNotBlank() || row.password.isNotBlank(),
            zeroLogging = false,
            auditUrl = HOME_URL,
            latencyMs = latencyMs,
            availabilityPercent = uptime,
            activeSessions = 0,
            isOnline = true,
            lastCheckedMs = nowMs,
            source = SOURCE,
            notes = notes,
            openVpnConfig = "",
            wireGuardConfig = "",
            createdAt = nowMs,
            updatedAt = nowMs
        )
    }

    @Serializable
    private data class NextData(val props: Props? = null)

    @Serializable
    private data class Props(@SerialName("pageProps") val pageProps: PageProps? = null)

    @Serializable
    private data class PageProps(
        val vpnList: List<Row> = emptyList(),
        val totalPages: Int = 1
    )

    @Serializable
    private data class Row(
        val ip: String = "",
        val host: String = "",
        val latency: String = "",
        val speed: String = "",
        val upTime: Int? = null,
        val updatedAt: String = "",
        val username: String = "",
        val password: String = "",
        val country: Country? = null
    )

    @Serializable
    private data class Country(
        val name: String = "",
        val countryCode: String = "",
        val code: String = ""
    )
}
