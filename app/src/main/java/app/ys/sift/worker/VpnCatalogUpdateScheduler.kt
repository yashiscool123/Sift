package app.ys.sift.worker

import android.content.Context
import androidx.work.Constraints
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.NetworkType
import androidx.work.PeriodicWorkRequestBuilder
import androidx.work.WorkManager
import app.ys.sift.data.datastore.AppPreferences
import kotlinx.coroutines.flow.first
import java.util.concurrent.TimeUnit

object VpnCatalogUpdateScheduler {

    suspend fun schedule(context: Context, appPreferences: AppPreferences) {
        val enabled = appPreferences.autoUpdateEnabled.first()
        val frequency = appPreferences.autoUpdateFrequency.first()
        val intervalHours = if (!enabled) null else intervalHours(frequency)
        if (intervalHours == null) {
            cancel(context)
            return
        }
        val constraints = Constraints.Builder()
            .setRequiredNetworkType(NetworkType.CONNECTED)
            .setRequiresBatteryNotLow(true)
            .build()
        val request = PeriodicWorkRequestBuilder<VpnCatalogRefreshWorker>(
            intervalHours,
            TimeUnit.HOURS
        )
            .setInitialDelay(intervalHours, TimeUnit.HOURS)
            .setConstraints(constraints)
            .build()
        WorkManager.getInstance(context).enqueueUniquePeriodicWork(
            VpnCatalogRefreshWorker.WORK_NAME,
            ExistingPeriodicWorkPolicy.UPDATE,
            request
        )
    }

    fun cancel(context: Context) {
        WorkManager.getInstance(context).cancelUniqueWork(VpnCatalogRefreshWorker.WORK_NAME)
    }

    private fun intervalHours(frequency: String): Long? = when (frequency) {
        AppPreferences.UPDATE_FREQUENCY_6H -> 6L
        AppPreferences.UPDATE_FREQUENCY_12H -> 12L
        AppPreferences.UPDATE_FREQUENCY_24H -> 24L
        AppPreferences.UPDATE_FREQUENCY_48H -> 48L
        AppPreferences.UPDATE_FREQUENCY_MANUAL -> null
        else -> 24L
    }
}
