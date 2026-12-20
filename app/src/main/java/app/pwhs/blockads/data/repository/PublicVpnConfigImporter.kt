package app.pwhs.blockads.data.repository

import app.pwhs.blockads.utils.WireGuardConfigParser
import app.pwhs.shared.data.entities.VpnServerEntry
import io.ktor.client.HttpClient
import io.ktor.client.request.get
import io.ktor.client.request.header
import io.ktor.client.statement.bodyAsText
import io.ktor.http.HttpHeaders
import io.ktor.http.isSuccess
import kotlinx.coroutines.CancellationException
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.decodeFromString
import kotlinx.serialization.json.Json

@Serializable
data class PublicConfigFile(
    val name: String = "",
    @SerialName("download_url") val downloadUrl: String? = null
)

/** Turns public .ovpn and WireGuard .conf text into VPN database entries. */
object PublicVpnConfigParser {
    private const val MAX_CHARS = 512 * 1024
    private val remoteRegex = Regex("^remote\\s+(\\S+)(?:\\s+(\\d+))?", RegexOption.IGNORE_CASE)
    private val countryRegex = Regex("_([A-Za-z]{2})(?:\\.[^.]+)?$")
    private val json = Json { ignoreUnknownKeys = true }

    fun parseGitHubContents(body: String): List<PublicConfigFile> =
        runCatching { json.decodeFromString<List<PublicConfigFile>>(body) }
            .getOrDefault(emptyList())
            .filter { it.name.isNotBlank() && !it.downloadUrl.isNullOrBlank() }

    fun parseOpenVpn(text: String, fileName: String, source: String): VpnServerEntry? {
        if (text.isBlank() || text.length > MAX_CHARS) return null
        val remoteLine = text.lineSequence().map { it.trim() }.firstOrNull { remoteRegex.containsMatchIn(it) } ?: return null
        val match = remoteRegex.find(remoteLine) ?: return null
        val host = match.groupValues[1].trim()
        if (host.isBlank()) return null
        val rawPort = match.groupValues[2]
        val port = if (rawPort.isEmpty()) 1194 else rawPort.toIntOrNull()?.takeIf { it in 1..65535 } ?: return null
        val name = fileName.substringBeforeLast('.').ifBlank { "Public OpenVPN" }
        val countryCode = countryRegex.find(fileName)?.groupValues?.getOrNull(1)?.uppercase().orEmpty()
        val now = System.currentTimeMillis()
        return VpnServerEntry(
            id = "public-ovpn-" + slug(source + "-" + fileName),
            name = name,
            provider = source,
            application = "Public config",
            country = if (countryCode.isNotEmpty()) countryCode else "Public list",
            countryCode = countryCode,
            host = host,
            port = port,
            protocol = "openvpn",
            isOnline = true,
            lastCheckedMs = now,
            source = "public:$source",
            notes = "Public .ovpn from github.com/$source",
            openVpnConfig = text,
            createdAt = now,
            updatedAt = now
        )
    }

    fun parseWireGuard(text: String, fileName: String, source: String): VpnServerEntry? {
        if (text.isBlank() || text.length > MAX_CHARS) return null
        if (!text.contains("[Interface]", ignoreCase = true) || !text.contains("[Peer]", ignoreCase = true)) return null
        val config = runCatching { WireGuardConfigParser.parse(text) }.getOrNull() ?: return null
        val peer = config.peers.firstOrNull { !it.endpoint.isNullOrBlank() } ?: return null
        val endpoint = peer.endpoint!!.trim()
        val colon = endpoint.lastIndexOf(':')
        if (colon <= 0) return null
        val host = endpoint.substring(0, colon).trim().removeSurrounding("[", "]")
        val port = endpoint.substring(colon + 1).trim().toIntOrNull()?.takeIf { it in 1..65535 } ?: return null
        if (host.isBlank()) return null
        val now = System.currentTimeMillis()
        return VpnServerEntry(
            id = "public-wg-" + slug(source + "-" + fileName),
            name = fileName.substringBeforeLast('.').ifBlank { "Public WireGuard" },
            provider = source,
            application = "Public config",
            country = "Public list",
            countryCode = "",
            host = host,
            port = port,
            protocol = "wireguard",
            isOnline = true,
            lastCheckedMs = now,
            source = "public:$source",
            notes = "Public WireGuard .conf from github.com/$source",
            wireGuardConfig = text,
            createdAt = now,
            updatedAt = now
        )
    }

    private fun slug(value: String): String =
        value.lowercase().map { if (it.isLetterOrDigit()) it else '-' }.joinToString("")
            .replace(Regex("-+"), "-").trim('-')
}

/** Downloads public OpenVPN .ovpn and WireGuard .conf files from documented third-party GitHub lists. */
class PublicVpnConfigImporter(private val client: HttpClient) {

    companion object {
        const val AUTO_OVPN_SOURCE = "9xN/auto-ovpn"
        const val AUTO_OVPN_CONTENTS_URL = "https://api.github.com/repos/9xN/auto-ovpn/contents/configs"
        const val WIREGUARD_CONF_SOURCE = "colourlessking/wireguard-configs"
        const val WIREGUARD_CONF_URL = "https://raw.githubusercontent.com/colourlessking/wireguard-configs/main/AAAAAAAAAAAAAA.conf"
        const val MAX_OVPN_FILES = 30
    }

    suspend fun fetch(): List<VpnServerEntry> {
        val results = mutableListOf<VpnServerEntry>()
        fetchAutoOvpn(results)
        fetchWireGuardConf(results)
        return results
    }

    private suspend fun fetchAutoOvpn(results: MutableList<VpnServerEntry>) {
        try {
            val response = client.get(AUTO_OVPN_CONTENTS_URL) {
                header(HttpHeaders.Accept, "application/vnd.github+json")
            }
            if (!response.status.isSuccess()) return
            val files = PublicVpnConfigParser.parseGitHubContents(response.bodyAsText())
                .filter { it.name.endsWith(".ovpn", ignoreCase = true) }
                .sortedBy { it.name.lowercase() }
                .take(MAX_OVPN_FILES)
            for (file in files) {
                val url = file.downloadUrl ?: continue
                try {
                    val raw = client.get(url)
                    if (!raw.status.isSuccess()) continue
                    PublicVpnConfigParser.parseOpenVpn(raw.bodyAsText(), file.name, AUTO_OVPN_SOURCE)?.let { results.add(it) }
                } catch (e: CancellationException) {
                    throw e
                } catch (_: Exception) {
                    // Skip one bad file and keep the rest.
                }
            }
        } catch (e: CancellationException) {
            throw e
        } catch (_: Exception) {
            // Source unavailable; the other source can still work.
        }
    }

    private suspend fun fetchWireGuardConf(results: MutableList<VpnServerEntry>) {
        try {
            val raw = client.get(WIREGUARD_CONF_URL)
            if (!raw.status.isSuccess()) return
            PublicVpnConfigParser.parseWireGuard(raw.bodyAsText(), "AAAAAAAAAAAAAA.conf", WIREGUARD_CONF_SOURCE)
                ?.let { results.add(it) }
        } catch (e: CancellationException) {
            throw e
        } catch (_: Exception) {
            // Source unavailable.
        }
    }
}
