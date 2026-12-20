package app.pwhs.blockads.utils

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.Socket
import java.nio.channels.SocketChannel
import javax.net.ssl.HostnameVerifier
import javax.net.ssl.HttpsURLConnection
import javax.net.ssl.SSLSocket
import javax.net.ssl.SSLSocketFactory

data class InternetProbeResult(
    val ok: Boolean,
    val latencyMs: Long = 0L,
    val error: String = "",
)

/**
 * Verifies real internet access by fetching a captive-portal 204 endpoint.
 * HTTPS/443 is tried first so port-80 firewalls do not fail a working tunnel.
 * When [protectSocket] is set the socket bypasses the local VPN, so the caller can
 * distinguish physical internet from internet through the active tunnel.
 */
object InternetAccessProbe {
    private const val DEFAULT_TIMEOUT_MS = 6000
    private const val ATTEMPT_TIMEOUT_MS = 2000
    private const val PROBE_PATH = "/generate_204"

    private data class Endpoint(
        val ip: String,
        val host: String,
        val port: Int,
        val tls: Boolean,
    )

    private val endpoints = listOf(
        Endpoint("104.16.132.229", "cp.cloudflare.com", 443, tls = true),
        Endpoint("104.16.132.229", "cp.cloudflare.com", 80, tls = false),
        Endpoint("1.1.1.1", "cp.cloudflare.com", 443, tls = true),
        Endpoint("1.1.1.1", "cp.cloudflare.com", 80, tls = false),
        Endpoint("104.16.133.229", "cp.cloudflare.com", 443, tls = true),
        Endpoint("104.16.133.229", "cp.cloudflare.com", 80, tls = false),
        Endpoint("8.8.8.8", "dns.google", 443, tls = true),
    )

    /** Test hook; production always uses the real HTTP probe. */
    @Volatile
    internal var testOverride: (suspend () -> InternetProbeResult)? = null

    suspend fun probe(
        timeoutMs: Int = DEFAULT_TIMEOUT_MS,
        protectSocket: ((Socket) -> Boolean)? = null,
    ): InternetProbeResult {
        testOverride?.let { return it() }
        return withContext(Dispatchers.IO) {
            val start = System.nanoTime()
            val deadline = System.currentTimeMillis() + timeoutMs.coerceAtLeast(500)
            var lastError = "No response from internet endpoint"
            for (endpoint in endpoints) {
                val remaining = deadline - System.currentTimeMillis()
                if (remaining <= 0L) break
                val attemptDeadline = minOf(deadline, System.currentTimeMillis() + remaining.coerceAtMost(ATTEMPT_TIMEOUT_MS.toLong()))
                val attempt = remainingMs(attemptDeadline)
                var channel: SocketChannel? = null
                var activeSocket: Socket? = null
                try {
                    channel = SocketChannel.open()
                    channel.configureBlocking(true)
                    val rawSocket = channel.socket()
                    if (protectSocket != null && !protectSocket(rawSocket)) {
                        lastError = "Could not protect probe socket"
                        continue
                    }
                    rawSocket.soTimeout = attempt
                    rawSocket.connect(InetSocketAddress(InetAddress.getByName(endpoint.ip), endpoint.port), attempt)

                    activeSocket = if (endpoint.tls) {
                        val ssl = (SSLSocketFactory.getDefault() as SSLSocketFactory).createSocket(
                            rawSocket,
                            endpoint.host,
                            endpoint.port,
                            true,
                        ) as SSLSocket
                        ssl.soTimeout = remainingMs(attemptDeadline)
                        ssl.startHandshake()
                        val hostnameVerifier: HostnameVerifier = HttpsURLConnection.getDefaultHostnameVerifier()
                        if (!hostnameVerifier.verify(endpoint.host, ssl.session)) {
                            lastError = "TLS hostname verification failed"
                            continue
                        }
                        ssl
                    } else {
                        rawSocket
                    }

                    activeSocket.soTimeout = remainingMs(attemptDeadline)
                    val request = "GET $PROBE_PATH HTTP/1.1\r\n" +
                        "Host: ${endpoint.host}\r\n" +
                        "User-Agent: Sift/1.0\r\n" +
                        "Connection: close\r\n\r\n"
                    activeSocket.getOutputStream().apply {
                        write(request.toByteArray(Charsets.ISO_8859_1))
                        flush()
                    }
                    val statusLine = activeSocket.getInputStream()
                        .bufferedReader(Charsets.ISO_8859_1)
                        .readLine()
                        .orEmpty()
                    val status = parseStatusCode(statusLine)
                    if (status == 204 || status == 200) {
                        return@withContext InternetProbeResult(
                            ok = true,
                            latencyMs = (System.nanoTime() - start) / 1_000_000L,
                        )
                    }
                    lastError = if (status != null) "HTTP $status" else "Invalid HTTP response"
                } catch (e: Exception) {
                    lastError = e.message?.takeIf { it.isNotBlank() } ?: "Probe failed"
                } finally {
                    runCatching { activeSocket?.close() }
                    runCatching { channel?.close() }
                }
            }
            InternetProbeResult(
                ok = false,
                latencyMs = (System.nanoTime() - start) / 1_000_000L,
                error = lastError,
            )
        }
    }

    private fun remainingMs(deadline: Long): Int =
        (deadline - System.currentTimeMillis()).coerceAtLeast(1L).toInt()

    internal fun parseStatusCode(statusLine: String): Int? {
        val parts = statusLine.trim().split(' ')
        if (parts.size < 2 || !parts[0].startsWith("HTTP/", ignoreCase = true)) return null
        return parts[1].toIntOrNull()
    }
}
