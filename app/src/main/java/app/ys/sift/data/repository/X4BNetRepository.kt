package app.ys.sift.data.repository

import android.content.Context
import io.ktor.client.HttpClient
import io.ktor.client.request.get
import io.ktor.client.request.header
import io.ktor.client.statement.bodyAsText
import io.ktor.http.HttpHeaders
import io.ktor.http.isSuccess
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import timber.log.Timber
import java.io.File

class X4BNetRepository(
    private val context: Context,
    private val client: HttpClient
) {
    suspend fun refresh(): Result<Int> = withContext(Dispatchers.IO) {
        try {
            Result.success(sync())
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            Result.failure(e)
        }
    }

    private suspend fun sync(): Int {
        val ranges = LinkedHashSet<String>()
        val errors = mutableListOf<String>()
        for (url in listOf(X4BNetParser.VPN_IPV4_URL, X4BNetParser.DATACENTER_IPV4_URL)) {
            try {
                val response = client.get(url) {
                    header(HttpHeaders.UserAgent, USER_AGENT)
                    header(HttpHeaders.Accept, "text/plain")
                }
                if (!response.status.isSuccess()) {
                    errors += "$url HTTP ${response.status.value}"
                    continue
                }
                ranges += X4BNetParser.parse(response.bodyAsText())
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                errors += "$url: ${e.message ?: "failed"}"
            }
        }
        if (ranges.isEmpty()) {
            throw IllegalStateException(errors.joinToString("; ").ifBlank { "X4BNet returned no ranges" })
        }
        if (errors.isNotEmpty()) {
            Timber.w("X4BNet partial sync: %s", errors.joinToString("; "))
        }
        val target = File(context.filesDir, X4BNetParser.FILE_NAME)
        val temp = File(context.filesDir, "${X4BNetParser.FILE_NAME}.tmp")
        temp.writeText(ranges.joinToString("\n"))
        if (target.exists()) target.delete()
        if (!temp.renameTo(target)) {
            target.writeText(ranges.joinToString("\n"))
            temp.delete()
        }
        return ranges.size
    }

    companion object {
        private const val USER_AGENT = "Sift/Android"
    }
}
