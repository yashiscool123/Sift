package app.ys.sift.receiver

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import app.ys.sift.data.datastore.AppPreferences
import app.ys.sift.service.PauseController
import app.ys.sift.utils.AppScope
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
