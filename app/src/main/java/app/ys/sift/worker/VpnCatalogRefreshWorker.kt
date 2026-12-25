package app.ys.sift.worker

import android.content.Context
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import androidx.work.CoroutineWorker
import androidx.work.WorkerParameters
import app.ys.sift.data.datastore.AppPreferences
import app.ys.sift.data.repository.VpnCatalogSyncManager
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.flow.first
import org.koin.core.component.KoinComponent
import org.koin.core.component.inject
import timber.log.Timber

/** Periodically refreshes VPN Gate, PublicVPNList, ProxyFreeOnly and X4BNet catalogs. */
class VpnCatalogRefreshWorker(
    context: Context,
    params: WorkerParameters
) : CoroutineWorker(context, params), KoinComponent {

    private val syncManager: VpnCatalogSyncManager by inject()
    private val appPreferences: AppPreferences by inject()

    companion object {
        const val WORK_NAME = "vpn_catalog_refresh_work"
    }

    override suspend fun doWork(): Result {
        return try {
            if (!appPreferences.autoUpdateEnabled.first()) return Result.success()
            if (appPreferences.autoUpdateWifiOnly.first() && !isUnmeteredOrWifi(applicationContext)) {
                Timber.d("VPN catalog refresh skipped: not on unmetered/Wi-Fi. Retrying later.")
                return Result.retry()
            }
            val summary = syncManager.syncAll()
            if (summary.errors.isNotEmpty()) {
                Timber.w("Scheduled VPN catalog refresh issues: %s", summary.errors.joinToString("; "))
            }
            if (summary.hasSuccess) Result.success() else Result.retry()
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            Timber.e(e, "Scheduled VPN catalog refresh failed")
            Result.retry()
        }
    }

    private fun isUnmeteredOrWifi(context: Context): Boolean {
        val cm = context.getSystemService(Context.CONNECTIVITY_SERVICE) as? ConnectivityManager ?: return true
        if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.M) {
            val capabilities = cm.getNetworkCapabilities(cm.activeNetwork)
            return capabilities != null && (
                capabilities.hasTransport(NetworkCapabilities.TRANSPORT_WIFI) ||
                    capabilities.hasTransport(NetworkCapabilities.TRANSPORT_ETHERNET) ||
                    capabilities.hasCapability(NetworkCapabilities.NET_CAPABILITY_NOT_METERED)
                )
        }
        @Suppress("DEPRECATION")
        val info = cm.activeNetworkInfo ?: return false
        @Suppress("DEPRECATION")
        return info.isConnected && (
            info.type == ConnectivityManager.TYPE_WIFI ||
                info.type == ConnectivityManager.TYPE_ETHERNET
            )
    }
}
