package app.ys.sift.worker

import androidx.work.ListenableWorker.Result
import androidx.work.NetworkType
import androidx.work.WorkInfo
import app.ys.sift.data.datastore.AppPreferences
import app.ys.sift.data.repository.VpnCatalogSyncManager
import app.ys.sift.data.repository.VpnCatalogSyncSummary
import io.mockk.coEvery
import io.mockk.coVerify
import io.mockk.every
import io.mockk.mockk
import kotlinx.coroutines.flow.flowOf
import kotlinx.coroutines.runBlocking
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.koin.dsl.module
import org.robolectric.RobolectricTestRunner
import java.util.concurrent.TimeUnit

@RunWith(RobolectricTestRunner::class)
class VpnCatalogRefreshWorkerTest {

    private var autoUpdate = true
    private var frequency = AppPreferences.UPDATE_FREQUENCY_24H
    private val prefs: AppPreferences = mockk {
        every { autoUpdateEnabled } answers { flowOf(autoUpdate) }
        every { autoUpdateFrequency } answers { flowOf(frequency) }
        every { autoUpdateWifiOnly } returns flowOf(false)
    }
    private val syncManager: VpnCatalogSyncManager = mockk()
    private val h = WorkerHarness(module {
        single { prefs }
        single { syncManager }
    })

    @After
    fun tearDown() = h.close()

    @Test
    fun `worker refreshes all catalogs and succeeds when one source loads`() = runBlocking {
        coEvery { syncManager.syncAll() } returns VpnCatalogSyncSummary(
            publicVpnListCount = 12,
            errors = listOf("X4BNet: timeout")
        )
        assertEquals(Result.success(), h.run<VpnCatalogRefreshWorker>())
        coVerify(exactly = 1) { syncManager.syncAll() }
    }

    @Test
    fun `worker retries when every catalog source fails`() = runBlocking {
        coEvery { syncManager.syncAll() } returns VpnCatalogSyncSummary(
            errors = listOf("vpngate.net: timeout", "publicvpnlist.com: timeout")
        )
        assertEquals(Result.retry(), h.run<VpnCatalogRefreshWorker>())
    }

    @Test
    fun `worker skips refresh when auto-update is off`() = runBlocking {
        autoUpdate = false
        assertEquals(Result.success(), h.run<VpnCatalogRefreshWorker>())
        coVerify(exactly = 0) { syncManager.syncAll() }
    }

    @Test
    fun `scheduler follows the auto-update frequency and cancels when off or manual`() = runBlocking {
        VpnCatalogUpdateScheduler.schedule(h.app, prefs)
        assertEquals(1, currentVpnWork().size)
        assertEquals(TimeUnit.HOURS.toMillis(24), currentVpnWork().single().periodicityInfo!!.repeatIntervalMillis)
        assertEquals(NetworkType.CONNECTED, currentVpnWork().single().constraints.requiredNetworkType)

        frequency = AppPreferences.UPDATE_FREQUENCY_6H
        VpnCatalogUpdateScheduler.schedule(h.app, prefs)
        assertEquals(TimeUnit.HOURS.toMillis(6), currentVpnWork().single().periodicityInfo!!.repeatIntervalMillis)

        frequency = AppPreferences.UPDATE_FREQUENCY_MANUAL
        VpnCatalogUpdateScheduler.schedule(h.app, prefs)
        assertTrue(currentVpnWork().isEmpty())

        frequency = AppPreferences.UPDATE_FREQUENCY_12H
        VpnCatalogUpdateScheduler.schedule(h.app, prefs)
        assertEquals(TimeUnit.HOURS.toMillis(12), currentVpnWork().single().periodicityInfo!!.repeatIntervalMillis)

        autoUpdate = false
        VpnCatalogUpdateScheduler.schedule(h.app, prefs)
        assertTrue(currentVpnWork().isEmpty())
    }

    private fun currentVpnWork() = h.uniqueWork(VpnCatalogRefreshWorker.WORK_NAME)
        .filter { it.state != WorkInfo.State.CANCELLED }
}
