package app.ys.sift.data.repository

import app.ys.shared.data.entities.ProxyProfile
import app.ys.shared.data.entities.VpnServerEntry
import app.ys.shared.utils.ProxyLinkParser
import io.ktor.client.HttpClient
import io.ktor.client.request.get
import io.ktor.client.request.header
import io.ktor.client.request.post
import io.ktor.client.request.setBody
import io.ktor.client.statement.bodyAsText
import io.ktor.http.ContentType
import io.ktor.http.HttpHeaders
import io.ktor.http.contentType
import io.ktor.http.isSuccess
import kotlinx.coroutines.CancellationException
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive

/** Downloads per-server configs on demand so catalog entries can be used for real connections. */
internal class VpnCatalogConfigFetcher(private val client: HttpClient) {
    private val json = Json { ignoreUnknownKeys = true; isLenient = true }

    suspend fun resolveOpenVpnConfig(entry: VpnServerEntry): Result<String> = try {
        Result.success(
            when {
                entry.openVpnConfig.isNotBlank() -> entry.openVpnConfig
                entry.source == ProxyFreeOnlyParser.SOURCE -> fetchProxyFreeOnlyConfig(entry)
                entry.source == PublicVpnListParser.SOURCE || entry.source == PublicVpnListAllServersParser.SOURCE ->
                    fetchPublicVpnListOpenVpnConfig(entry)
                else -> throw IllegalStateException("OpenVPN config is missing. Refresh the VPN list.")
            }
        )
    } catch (e: CancellationException) {
        throw e
    } catch (e: Exception) {
        Result.failure(e)
    }

    suspend fun resolveProxyProfile(entry: VpnServerEntry): Result<ProxyProfile> = try {
        val uri = if (entry.proxyConfig.isNotBlank()) {
            entry.proxyConfig
        } else {
            val detailUrl = entry.auditUrl.trim()
            if (detailUrl.isBlank()) throw IllegalStateException("Server detail page is missing")
            val html = getText(detailUrl, "text/html")
            val link = VpnCatalogConfigSupport.extractProxyConfigLink(html)
                ?: throw IllegalStateException("No downloadable config link for this server")
            val body = getText(link, "text/plain, application/json")
            body.trim().let { text ->
                if (text.startsWith("{")) {
                    runCatching {
                        json.parseToJsonElement(text).jsonObject["config_uri"]?.jsonPrimitive?.content
                    }.getOrNull()
                } else {
                    text
                }
            }.let { VpnCatalogConfigSupport.extractProxyUri(it.orEmpty()) }
                ?: throw IllegalStateException("The server did not return a usable proxy config")
        }
        val parsed = ProxyLinkParser.parse(uri).getOrElse {
            throw IllegalStateException("Unsupported proxy config: ${it.message ?: "parse error"}")
        }
        Result.success(
            parsed.copy(
                id = "vpn-${entry.id}",
                name = "${entry.provider.ifEmpty { "VPN" }} - ${entry.country.ifEmpty { entry.name }}",
                tag = entry.countryCode
            )
        )
    } catch (e: CancellationException) {
        throw e
    } catch (e: Exception) {
        Result.failure(e)
    }

    private suspend fun fetchProxyFreeOnlyConfig(entry: VpnServerEntry): String {
        var lastError = "Could not download the VPN Gate OpenVPN template"
        for (url in VpnCatalogConfigSupport.VPN_GATE_URLS) {
            try {
                val body = getText(url, "text/plain")
                val template = body.lineSequence()
                    .mapNotNull { VpnCatalogConfigSupport.decodeVpnGateConfig(it) }
                    .firstOrNull()
                if (template != null) {
                    return VpnCatalogConfigSupport.buildProxyFreeOnlyOpenVpnConfig(template, entry.host)
                }
                lastError = "VPN Gate returned no OpenVPN template"
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                lastError = e.message ?: "VPN Gate template download failed"
            }
        }
        throw IllegalStateException(lastError)
    }

    private suspend fun fetchPublicVpnListOpenVpnConfig(entry: VpnServerEntry): String {
        val id = VpnCatalogConfigSupport.numericId(entry)
            ?: throw IllegalStateException("PublicVPNList server ID is missing")
        val referer = entry.auditUrl.ifBlank { "${VpnCatalogConfigSupport.PUBLIC_VPN_LIST_BASE}/download/$id/" }
        val tokenResponse = client.post(VpnCatalogConfigSupport.PUBLIC_VPN_LIST_TOKEN_URL) {
            header(HttpHeaders.UserAgent, USER_AGENT)
            header(HttpHeaders.Accept, "application/json")
            contentType(ContentType.Application.FormUrlEncoded)
            header("X-Requested-With", "XMLHttpRequest")
            header("Referer", referer)
            setBody("id=$id")
        }
        if (!tokenResponse.status.isSuccess()) {
            throw IllegalStateException("PublicVPNList config token HTTP ${tokenResponse.status.value}")
        }
        val tokenBody = tokenResponse.bodyAsText()
        val relative = runCatching {
            json.parseToJsonElement(tokenBody).jsonObject["url"]?.jsonPrimitive?.content
        }.getOrNull()?.takeIf { it.isNotBlank() }
            ?: throw IllegalStateException("PublicVPNList did not return a download link")
        val downloadUrl = if (relative.startsWith("http://", ignoreCase = true) ||
            relative.startsWith("https://", ignoreCase = true)
        ) relative else VpnCatalogConfigSupport.PUBLIC_VPN_LIST_BASE.trimEnd('/') + "/" + relative.trimStart('/')
        val config = getText(downloadUrl, "*/*", referer)
        if (!config.contains("remote ", ignoreCase = true)) {
            throw IllegalStateException("PublicVPNList returned an invalid OpenVPN config")
        }
        return config
    }

    private suspend fun getText(url: String, accept: String, referer: String? = null): String {
        val response = client.get(url) {
            header(HttpHeaders.UserAgent, USER_AGENT)
            header(HttpHeaders.Accept, accept)
            if (!referer.isNullOrBlank()) header("Referer", referer)
        }
        if (!response.status.isSuccess()) {
            throw IllegalStateException("Download HTTP ${response.status.value}")
        }
        return response.bodyAsText()
    }

    companion object {
        private const val USER_AGENT = "Sift/Android"
    }
}
