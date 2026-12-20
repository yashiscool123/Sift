package app.pwhs.blockads.receiver

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import app.pwhs.blockads.data.datastore.AppPreferences
import app.pwhs.blockads.service.PauseController
import app.pwhs.blockads.utils.AppScope
import kotlinx.coroutines.launch
import timber.log.Timber

/** Resumes protection when a "pause until Wi-Fi changes" pause sees a different network. */
class PauseWifiReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent?) {
        val pending = goAsync()
        val appContext = context.applicationContext
        AppScope.io.launch {
            try {
                val prefs = AppPreferences(appContext)
                if (!prefs.getPauseUntilWifiChangeSnapshot()) return@launch
                val savedId = prefs.getPauseWifiNetworkIdSnapshot()
                val currentId = PauseController.currentWifiNetworkId(appContext)
                if (savedId == currentId) return@launch
                val rootProxy = prefs.getPauseRootProxySnapshot()
                prefs.clearPauseState()
                PauseController.startPausedService(appContext, rootProxy)
            } catch (e: Exception) {
                Timber.w(e, "Failed to resume after Wi-Fi change")
            } finally {
                pending.finish()
            }
        }
    }
}
