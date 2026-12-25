package app.ys.sift.data.repository

import app.ys.shared.data.dao.VpnServerDao
import app.ys.shared.data.entities.VpnServerEntry
import io.ktor.client.HttpClient
import io.ktor.client.request.get
import io.ktor.client.request.header
import io.ktor.client.statement.bodyAsText
import io.ktor.http.HttpHeaders
import io.ktor.http.isSuccess
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.withContext
import timber.log.Timber

class PublicVpnListRepository(
    private val client: HttpClient,
    private val dao: VpnServerDao
) {
    suspend fun refresh(): Result<Int> = withContext(Dispatchers.IO) {
        try {
            val (jsonResult, allServersResult) = coroutineScope {
                val openVpn = async { fetchOpenVpnEntries() }
                val allServers = async { fetchAllServersEntries() }
                openVpn.await() to allServers.await()
            }
            val entries = mutableListOf<VpnServerEntry>()
            val completedSources = mutableSetOf<String>()
            val errors = mutableListOf<String>()
            jsonResult.fold(
                onSuccess = {
                    entries += it
                    completedSources += PublicVpnListParser.SOURCE
                },
                onFailure = { errors += "OpenVPN list: ${it.message ?: "failed"}" }
            )
            allServersResult.fold(
                onSuccess = {
                    entries += it
                    completedSources += PublicVpnListAllServersParser.SOURCE
                },
                onFailure = { errors += "all-servers: ${it.message ?: "failed"}" }
            )
            if (entries.isEmpty()) {
                throw IllegalStateException(errors.joinToString("; ").ifBlank { "PublicVPNList returned no servers" })
            }
            if (errors.isNotEmpty()) {
                Timber.w("PublicVPNList partial sync: %s", errors.joinToString("; "))
            }
            val updated = mergeAndStore(entries, completedSources)
            Result.success(updated)
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            Result.failure(e)
        }
    }

    private suspend fun mergeAndStore(
        entries: List<VpnServerEntry>,
        completedSources: Set<String>
    ): Int {
        val existing = dao.getAllSync().associateBy { it.id }
        val now = System.currentTimeMillis()
        val updated = entries.map { entry ->
            val old = existing[entry.id]
            if (old == null) {
                entry
            } else {
                entry.copy(
                    usernameEnc = old.usernameEnc,
                    passwordEnc = old.passwordEnc,
                    openVpnConfig = entry.openVpnConfig.ifBlank { old.openVpnConfig },
                    wireGuardConfig = entry.wireGuardConfig.ifBlank { old.wireGuardConfig },
                    createdAt = old.createdAt,
                    updatedAt = now
                )
            }
        }
        val idsBySource = updated.groupBy { it.source }
            .mapValues { (_, list) -> list.mapTo(HashSet()) { it.id } }
        existing.values
            .filter { it.source in completedSources && it.id !in (idsBySource[it.source] ?: emptySet()) }
            .forEach { dao.deleteById(it.id) }
        dao.upsertAll(updated)
        return updated.size
    }

    private suspend fun fetchOpenVpnEntries(): Result<List<VpnServerEntry>> = runCatching {
        val html = try {
            val response = client.get(PublicVpnListParser.HOME_URL) {
                header(HttpHeaders.UserAgent, USER_AGENT)
                header(HttpHeaders.Accept, "text/html")
            }
            if (response.status.isSuccess()) response.bodyAsText() else ""
        } catch (e: CancellationException) {
            throw e
        } catch (_: Exception) {
            ""
        }
        val dataUrl = PublicVpnListParser.resolveDataUrl(html)
        val response = client.get(dataUrl) {
            header(HttpHeaders.UserAgent, USER_AGENT)
            header(HttpHeaders.Accept, "application/json")
            header("X-Requested-With", "XMLHttpRequest")
            header("Referer", PublicVpnListParser.HOME_URL)
        }
        if (!response.status.isSuccess()) {
            throw IllegalStateException("PublicVPNList HTTP ${response.status.value}")
        }
        PublicVpnListParser.parse(response.bodyAsText())
    }

    private suspend fun fetchAllServersEntries(): Result<List<VpnServerEntry>> = try {
        val now = System.currentTimeMillis()
        val firstHtml = fetchAllServersPage(1)
        val byId = LinkedHashMap<String, VpnServerEntry>()
        PublicVpnListAllServersParser.parse(firstHtml, now)
            .filter { it.protocol != "openvpn" }
            .forEach { byId[it.id] = it }
        val totalPages = PublicVpnListAllServersParser.extractTotalPages(firstHtml)
        for (chunk in (2..totalPages).chunked(4)) {
            val pages = coroutineScope {
                chunk.map { page -> async { fetchAllServersPage(page) } }.awaitAll()
            }
            pages.forEach { html ->
                PublicVpnListAllServersParser.parse(html, now)
                    .filter { it.protocol != "openvpn" }
                    .forEach { byId[it.id] = it }
            }
        }
        Result.success(byId.values.toList())
    } catch (e: CancellationException) {
        throw e
    } catch (e: Exception) {
        Result.failure(e)
    }

    private suspend fun fetchAllServersPage(page: Int): String {
        val url = if (page <= 1) {
            PublicVpnListAllServersParser.ALL_SERVERS_URL
        } else {
            "${PublicVpnListAllServersParser.ALL_SERVERS_URL}?page=$page"
        }
        val response = client.get(url) {
            header(HttpHeaders.UserAgent, USER_AGENT)
            header(HttpHeaders.Accept, "text/html")
            header("Referer", PublicVpnListParser.HOME_URL)
        }
        if (!response.status.isSuccess()) {
            throw IllegalStateException("PublicVPNList all-servers page $page HTTP ${response.status.value}")
        }
        val html = response.bodyAsText()
        if (html.isBlank()) {
            throw IllegalStateException("PublicVPNList all-servers page $page was empty")
        }
        return html
    }

    companion object {
        private const val USER_AGENT = "Sift/Android"
    }
}
