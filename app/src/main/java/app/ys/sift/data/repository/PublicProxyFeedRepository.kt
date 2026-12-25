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

class PublicProxyFeedRepository(
    private val client: HttpClient,
    private val dao: VpnServerDao
) {
    suspend fun refresh(): Result<Int> = withContext(Dispatchers.IO) {
        try {
            val results = coroutineScope {
                PublicProxyFeedParser.FEEDS.map { (name, url) ->
                    async { fetchFeed(name, url) }
                }.awaitAll()
            }
            val entries = LinkedHashMap<String, VpnServerEntry>()
            val errors = mutableListOf<String>()
            results.forEach { result ->
                result.exceptionOrNull()?.let { errors += (it.message ?: "failed") }
                result.getOrNull()?.forEach { if (!entries.containsKey(it.id)) entries[it.id] = it }
            }
            if (entries.isEmpty()) {
                throw IllegalStateException(
                    errors.joinToString("; ").ifBlank { "Public proxy feeds returned no servers" }
                )
            }
            Result.success(store(entries.values.toList()))
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            Result.failure(e)
        }
    }

    private suspend fun fetchFeed(name: String, url: String): Result<List<VpnServerEntry>> = try {
        val response = client.get(url) {
            header(HttpHeaders.UserAgent, USER_AGENT)
            header(HttpHeaders.Accept, "text/plain, */*")
        }
        if (!response.status.isSuccess()) {
            throw IllegalStateException("$name HTTP ${response.status.value}")
        }
        val entries = PublicProxyFeedParser.parse(response.bodyAsText(), name, url)
        if (entries.isEmpty()) throw IllegalStateException("$name returned no usable proxy URIs")
        Result.success(entries)
    } catch (e: CancellationException) {
        throw e
    } catch (e: Exception) {
        Result.failure(e)
    }

    private suspend fun store(entries: List<VpnServerEntry>): Int {
        val existing = dao.getAllSync().associateBy { it.id }
        val now = System.currentTimeMillis()
        val updated = entries.map { entry ->
            val old = existing[entry.id]
            if (old == null) entry
            else entry.copy(
                createdAt = old.createdAt,
                usernameEnc = old.usernameEnc,
                passwordEnc = old.passwordEnc,
                updatedAt = now
            )
        }
        val ids = updated.mapTo(HashSet()) { it.id }
        existing.values
            .filter { it.source == PublicProxyFeedParser.SOURCE && it.id !in ids }
            .forEach { dao.deleteById(it.id) }
        dao.upsertAll(updated)
        return updated.size
    }

    companion object {
        private const val USER_AGENT = "Sift/Android"
    }
}
