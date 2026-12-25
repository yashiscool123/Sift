package app.ys.sift.data.repository

import app.ys.shared.data.entities.VpnServerEntry
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import java.time.Instant
import java.util.Locale
import kotlin.math.roundToInt

object PublicVpnListParser {
    const val HOME_URL = "https://publicvpnlist.com/"
    const val FALLBACK_DATA_URL = "https://publicvpnlist.com/local/api/vpn-data.php"
    const val SOURCE = "publicvpnlist.com"
    const val APPLICATION = "PublicVPNList (OpenVPN)"

    private val json = Json {
        ignoreUnknownKeys = true
        isLenient = true
        coerceInputValues = true
    }
    private val scriptTagRegex = Regex(
        "<script\\b[^>]*\\bid\\s*=\\s*[\"']vpn-data[\"'][^>]*>",
        RegexOption.IGNORE_CASE
    )
    private val dataSrcRegex = Regex(
        "\\bdata-src\\s*=\\s*[\"']([^\"']+)[\"']",
        RegexOption.IGNORE_CASE
    )
    private val countryCodes = mapOf(
        "australia" to "AU",
        "bangladesh" to "BD",
        "belarus" to "BY",
        "belgium" to "BE",
        "brazil" to "BR",
        "bulgaria" to "BG",
        "canada" to "CA",
        "costa-rica" to "CR",
        "croatia-local-name-hrvatska" to "HR",
        "czech-republic" to "CZ",
        "ecuador" to "EC",
        "egypt" to "EG",
        "finland" to "FI",
        "france" to "FR",
        "georgia" to "GE",
        "grenada" to "GD",
        "hong-kong" to "HK",
        "hungary" to "HU",
        "india" to "IN",
        "indonesia" to "ID",
        "ireland" to "IE",
        "italy" to "IT",
        "japan" to "JP",
        "latvia" to "LV",
        "lithuania" to "LT",
        "moldova-republic-of" to "MD",
        "myanmar" to "MM",
        "netherlands" to "NL",
        "new-zealand" to "NZ",
        "peru" to "PE",
        "philippines" to "PH",
        "poland" to "PL",
        "portugal" to "PT",
        "romania" to "RO",
        "russia" to "RU",
        "singapore" to "SG",
        "south-africa" to "ZA",
        "south-korea" to "KR",
        "spain" to "ES",
        "taiwan" to "TW",
        "thailand" to "TH",
        "uk" to "GB",
        "ukraine" to "UA",
        "usa" to "US",
        "vietnam" to "VN"
    )

    fun extractDataUrl(html: String): String? {
        val tag = scriptTagRegex.find(html)?.value ?: return null
        val src = dataSrcRegex.find(tag)?.groupValues?.getOrNull(1)?.trim().orEmpty()
        if (src.isEmpty()) return null
        return if (src.startsWith("http://", ignoreCase = true) ||
            src.startsWith("https://", ignoreCase = true)
        ) {
            src
        } else {
            HOME_URL.trimEnd('/') + "/" + src.trimStart('/')
        }
    }

    fun resolveDataUrl(html: String): String = extractDataUrl(html) ?: FALLBACK_DATA_URL

    fun parse(body: String, nowMs: Long = System.currentTimeMillis()): List<VpnServerEntry> {
        val rows = json.decodeFromString<List<PublicVpnListRow>>(body)
        return rows.mapNotNull { row -> toEntry(row, nowMs) }.distinctBy { it.id }
    }

    private fun toEntry(row: PublicVpnListRow, nowMs: Long): VpnServerEntry? {
        if (row.id <= 0) return null
        val host = row.host.trim().ifBlank { row.ip.trim() }
        if (host.isBlank() || row.port !in 1..65535) return null
        val country = row.countryName.trim().ifBlank { row.country.trim() }
        val code = countryCodes[row.country.trim().lowercase()].orEmpty()
        val speed = row.speed ?: row.checkerMeasuredThroughputMbps
        val latency = row.latency ?: row.checkerMeasuredTunnelRttMs
        val success = row.successRate?.let { (it * 100.0).roundToInt().coerceIn(0, 100) }
        val verified = row.isWorking == true || row.isVerified == true
        val detailUrl = row.detailUrl.trim().let { path ->
            when {
                path.startsWith("http://", ignoreCase = true) ||
                    path.startsWith("https://", ignoreCase = true) -> path
                path.isNotBlank() -> HOME_URL.trimEnd('/') + "/" + path.trimStart('/')
                else -> "${HOME_URL}server/${row.id}/"
            }
        }
        val notes = buildList {
            add("#${row.id}")
            row.proto.trim().takeIf { it.isNotBlank() }?.let { add(it.uppercase()) }
            speed?.let { add("${trimNumber(it)} Mbps") }
            latency?.let { add("${trimNumber(it)} ms") }
            success?.let { add("$it% success") }
            row.freshness.trim().takeIf { it.isNotBlank() }?.let { add(it) }
            row.verificationLabel.trim().takeIf { it.isNotBlank() }?.let { add(it) }
        }.joinToString(" · ")
        val checkedAt = parseTime(row.checkedAt) ?: parseTime(row.measuredAt) ?: nowMs
        return VpnServerEntry(
            id = "publicvpnlist:${row.id}",
            name = "${country.ifBlank { host }} #${row.id}",
            provider = row.source.trim().ifBlank { "PublicVPNList" },
            application = APPLICATION,
            country = country,
            countryCode = code,
            host = host,
            port = row.port,
            protocol = "openvpn",
            requiresAuth = false,
            zeroLogging = false,
            auditUrl = detailUrl,
            latencyMs = latency?.toLong(),
            availabilityPercent = success,
            activeSessions = 0,
            isOnline = if (verified) true else null,
            lastCheckedMs = checkedAt,
            source = SOURCE,
            notes = notes,
            openVpnConfig = "",
            wireGuardConfig = "",
            createdAt = nowMs,
            updatedAt = nowMs
        )
    }

    private fun parseTime(value: String?): Long? =
        value?.trim()?.takeIf { it.isNotBlank() }
            ?.let { runCatching { Instant.parse(it).toEpochMilli() }.getOrNull() }

    private fun trimNumber(value: Double): String =
        if (value == value.toLong().toDouble()) {
            value.toLong().toString()
        } else {
            String.format(Locale.US, "%.2f", value).trimEnd('0').trimEnd('.')
        }

    @Serializable
    private data class PublicVpnListRow(
        val id: Long = 0,
        val country: String = "",
        val countryName: String = "",
        val host: String = "",
        val ip: String = "",
        val port: Int = 0,
        val proto: String = "",
        val source: String = "",
        val speed: Double? = null,
        val latency: Double? = null,
        @SerialName("checkerMeasuredThroughputMbps") val checkerMeasuredThroughputMbps: Double? = null,
        @SerialName("checkerMeasuredTunnelRttMs") val checkerMeasuredTunnelRttMs: Double? = null,
        val successRate: Double? = null,
        val freshness: String = "",
        val verificationLabel: String = "",
        @SerialName("isWorking") val isWorking: Boolean? = null,
        @SerialName("isVerified") val isVerified: Boolean? = null,
        val checkedAt: String? = null,
        val measuredAt: String? = null,
        val detailUrl: String = ""
    )
}
