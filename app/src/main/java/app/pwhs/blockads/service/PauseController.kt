package app.pwhs.blockads.service

import android.content.Context
import android.content.Intent
import android.net.wifi.WifiManager
import android.os.Build
import app.pwhs.blockads.data.datastore.AppPreferences
import app.pwhs.blockads.utils.AppScope
import kotlinx.coroutines.launch

/** Shared pause duration choices and helpers for timed / Wi-Fi-change pauses. */
object PauseController {
    const val ACTION_PAUSE = "app.pwhs.blockads.PAUSE_VPN"
    const val EXTRA_PAUSE_UNTIL_MS = "pause_until_ms"
    const val EXTRA_PAUSE_UNTIL_WIFI = "pause_until_wifi"
    const val EXTRA_PAUSE_WIFI_NETWORK_ID = "pause_wifi_network_id"

    const val DURATION_15_MIN = 15 * 60_000L
    const val DURATION_30_MIN = 30 * 60_000L
    const val DURATION_1_HOUR = 60 * 60_000L
    const val DURATION_4_HOURS = 4 * 60 * 60_000L

    @Suppress("DEPRECATION")
    fun currentWifiNetworkId(context: Context): Int = runCatching {
        val wifiManager = context.applicationContext
            .getSystemService(Context.WIFI_SERVICE) as? WifiManager
        wifiManager?.connectionInfo?.networkId ?: -1
    }.getOrDefault(-1)

    fun clearPauseStateAsync(context: Context) {
        val appContext = context.applicationContext
        AppScope.io.launch {
            runCatching { AppPreferences(appContext).clearPauseState() }
        }
    }

    fun startPausedService(context: Context, rootProxy: Boolean) {
        val appContext = context.applicationContext
        val intent = if (rootProxy) {
            Intent(appContext, RootProxyService::class.java).apply {
                action = RootProxyService.ACTION_START
            }
        } else {
            Intent(appContext, AdBlockVpnService::class.java).apply {
                action = AdBlockVpnService.ACTION_START
            }
        }
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            appContext.startForegroundService(intent)
        } else {
            appContext.startService(intent)
        }
    }
}
