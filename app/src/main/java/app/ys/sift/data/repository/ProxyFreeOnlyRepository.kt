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

class ProxyFreeOnlyRepository(
    private val client: HttpClient,
    private val dao: VpnServerDao
) {
    suspend fun refresh(): Result<Int> = withContext(Dispatchers.IO) {
        try {
            val entries = fetchAllEntries()
            Result.success(store(entries))
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            Result.failure(e)
        }
    }

    private suspend fun store(entries: List<VpnServerEntry>): Int {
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
        val ids = updated.mapTo(HashSet()) { it.id }
        existing.values
            .filter { it.source == ProxyFreeOnlyParser.SOURCE && it.id !in ids }
            .forEach { dao.deleteById(it.id) }
        dao.upsertAll(updated)
        return updated.size
    }

    private suspend fun fetchAllEntries(): List<VpnServerEntry> {
        val now = System.currentTimeMillis()
        val first = ProxyFreeOnlyParser.parsePage(fetchPage(1), now)
        if (first.entries.isEmpty()) throw IllegalStateException("ProxyFreeOnly returned no servers")
        val entries = LinkedHashMap<String, VpnServerEntry>()
        first.entries.forEach { entries[it.id] = it }
        for (chunk in (2..first.totalPages).chunked(4)) {
            val pages = coroutineScope {
                chunk.map { page -> async { fetchPage(page) } }.awaitAll()
            }
            pages.forEach { html ->
                val parsed = ProxyFreeOnlyParser.parsePage(html, now)
                if (parsed.entries.isEmpty()) throw IllegalStateException("ProxyFreeOnly page returned no servers")
                parsed.entries.forEach { entries[it.id] = it }
            }
        }
        return entries.values.toList()
    }

    private suspend fun fetchPage(page: Int): String {
        val url = if (page <= 1) ProxyFreeOnlyParser.HOME_URL else "${ProxyFreeOnlyParser.HOME_URL}?page=$page"
        val response = client.get(url) {
            header(HttpHeaders.UserAgent, USER_AGENT)
            header(HttpHeaders.Accept, "text/html")
            header("Referer", ProxyFreeOnlyParser.HOME_URL)
        }
        if (!response.status.isSuccess()) {
            throw IllegalStateException("ProxyFreeOnly page $page HTTP ${response.status.value}")
        }
        return response.bodyAsText()
    }

    companion object {
        private const val USER_AGENT = "Sift/Android"
    }
}
