package app.pwhs.blockads.service

import app.pwhs.blockads.utils.InternetAccessProbe
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import timber.log.Timber

/**
 * Diagnostics classification of network connectivity.
 */
enum class ConnectionStatus {
    /** Physical internet is reachable and the tunnel carries internet traffic. */
    HEALTHY,

    /** Physical internet (Wi-Fi/Cellular) is unavailable. */
    NO_PHYSICAL_INTERNET,

    /** Physical internet is reachable, but the tunnel or proxy cannot reach the internet. */
    VPN_TUNNEL_STALLED
}

data class ProbeResult(
    val status: ConnectionStatus,
    val physicalOk: Boolean,
    val engineOk: Boolean,
    val latencyMs: Long,
    val internetOk: Boolean = engineOk
)

/**
 * "Connection Copilot" link-quality diagnostic probe inspired by ExpressVPN's LinkQualityManager.
 * Distinguishes between physical carrier/Wi-Fi connection loss vs VPN tunnel deadlock.
 */
class ConnectionQualityProbe(
    private val socketProtector: ((java.net.Socket) -> Boolean)? = null,
    private val isEngineRunning: () -> Boolean = { true },
    private val checkTunnelInternet: (suspend () -> Boolean)? = null,
) {
    companion object {
        private const val PROBE_TIMEOUT_MS = 4000

        fun classify(
            physicalOk: Boolean,
            engineOk: Boolean,
            internetOk: Boolean = engineOk,
        ): ConnectionStatus = when {
            !physicalOk -> ConnectionStatus.NO_PHYSICAL_INTERNET
            !engineOk || !internetOk -> ConnectionStatus.VPN_TUNNEL_STALLED
            else -> ConnectionStatus.HEALTHY
        }
    }

    /**
     * Probes external physical network using an HTTP 204 request on a protected socket
     * (bypassing TUN). Returns true only when real internet answers.
     */
    suspend fun probePhysicalInternet(): Boolean = withContext(Dispatchers.IO) {
        try {
            val result = InternetAccessProbe.probe(PROBE_TIMEOUT_MS, socketProtector)
            if (!result.ok) {
                Timber.d("Physical internet probe failed: ${result.error}")
            }
            result.ok
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            Timber.w(e, "Physical internet probe failed")
            false
        }
    }

    /**
     * Executes the diagnosis: physical internet, engine liveness, then the active
     * proxy/WireGuard path through [checkTunnelInternet]. Sift is excluded from the
     * VPN, so direct mode falls back to the direct internet probe.
     */
    suspend fun runDiagnosis(): ProbeResult = withContext(Dispatchers.IO) {
        val start = System.currentTimeMillis()
        val physical = probePhysicalInternet()
        val engine = isEngineRunning()
        val internet = if (physical && engine) {
            try {
                checkTunnelInternet?.invoke() ?: true
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                Timber.w(e, "Tunnel internet probe failed")
                false
            }
        } else {
            false
        }
        val latency = System.currentTimeMillis() - start

        ProbeResult(
            status = classify(physical, engine, internet),
            physicalOk = physical,
            engineOk = engine,
            latencyMs = latency,
            internetOk = internet
        )
    }
}
