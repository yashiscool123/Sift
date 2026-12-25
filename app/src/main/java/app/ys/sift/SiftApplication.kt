package app.ys.sift

import android.app.Application
import app.ys.sift.data.datastore.AppPreferences
import app.ys.sift.data.repository.VpnCatalogSyncManager
import app.ys.sift.di.appModule
import app.ys.sift.protonvpn.protonVpnModule
import app.ys.sift.update.updateModule
import app.ys.sift.worker.DailySummaryScheduler
import app.ys.sift.worker.FilterUpdateScheduler
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch
import org.koin.android.ext.android.inject
import org.koin.android.ext.koin.androidContext
import org.koin.android.ext.koin.androidLogger
import org.koin.core.context.startKoin
import timber.log.Timber
import timber.log.Timber.DebugTree
import app.ys.sift.utils.CrashReportingManager
import app.ys.sift.utils.FileLoggingTree


class SiftApplication : Application() {
    // Run startup DataStore migrations and scheduling off the main looper so Activity
    // attachBaseContext never deadlocks waiting on a Main-bound DataStore edit transform.
    private val applicationScope = CoroutineScope(SupervisorJob() + Dispatchers.IO)

    private var trustedNetworkManager: app.ys.sift.service.TrustedNetworkManager? = null
    private var autoProfileManager: app.ys.sift.service.AutoProfileManager? = null

    override fun onCreate() {
        super.onCreate()
        startKoin {
            androidLogger()
            androidContext(this@SiftApplication)
            modules(appModule, updateModule, protonVpnModule)
        }

        if (BuildConfig.DEBUG) {
            Timber.plant(DebugTree())
        }
        
        // Plant File logging tree for all builds to allow log export
        Timber.plant(FileLoggingTree(this))
        Timber.i(
            "=== Process started: Sift v%s (%d), pid=%d ===",
            BuildConfig.VERSION_NAME,
            BuildConfig.VERSION_CODE,
            android.os.Process.myPid()
        )
        app.ys.sift.data.logging.HttpDebugLogStore.init(this)

        // Schedule auto-update for filter lists after Koin is initialized
        val appPreferences: AppPreferences by inject()
        val geoIpManager: app.ys.sift.data.geoip.GeoIpManager by inject()
        val vpnCatalogSyncManager: VpnCatalogSyncManager by inject()
        applicationScope.launch {
            val summary = vpnCatalogSyncManager.syncAll()
            if (summary.errors.isNotEmpty()) {
                Timber.w("VPN catalog startup sync issues: %s", summary.errors.joinToString("; "))
            }
        }
        applicationScope.launch {
            // Restore Crash Reporting & Diagnostic File Logging state dynamically
            val isCrashReportingEnabled = appPreferences.crashReportingEnabled.first()
            CrashReportingManager.toggleSentry(this@SiftApplication, isCrashReportingEnabled)
            if (appPreferences.getLiteModeSnapshot()) {
                appPreferences.ml.setEnabled(true)
            }
            val isDiagnosticLoggingEnabled = appPreferences.diagnosticLoggingEnabled.first()
            FileLoggingTree.setEnabled(this@SiftApplication, isDiagnosticLoggingEnabled)

            // Move v6.3.0 single-config users onto the multi-profile schema.
            appPreferences.migrateLegacyWgConfigIfNeeded()

            FilterUpdateScheduler.scheduleFilterUpdate(this@SiftApplication, appPreferences)
            app.ys.sift.worker.ConfigUpdateScheduler.scheduleConfigUpdate(this@SiftApplication, appPreferences)
            app.ys.sift.worker.VpnCatalogUpdateScheduler.schedule(this@SiftApplication, appPreferences)
            app.ys.sift.ui.browser.rules.BrowserRuleUpdateWorker.schedule(this@SiftApplication)
            app.ys.sift.worker.GeoIpUpdateWorker.schedule(this@SiftApplication)
            app.ys.sift.worker.LogCleanupWorker.syncSchedule(
                this@SiftApplication,
                appPreferences.logRetentionDays.first()
            )

            // Schedule daily summary only if enabled
            if (appPreferences.dailySummaryEnabled.first()) {
                DailySummaryScheduler.scheduleDailySummary(this@SiftApplication)
            }

            // Warm up GeoIP database on IO thread
            app.ys.sift.data.geoip.GeoIpLookup.init(this@SiftApplication)

            // Fetch GeoIP database dynamically on fresh install if not present
            if (!geoIpManager.isDatabaseAvailable()) {
                geoIpManager.checkAndUpdate(force = false)
            }
        }

        // Trusted Wi-Fi networks (#197): auto-pause/resume on SSID change.
        trustedNetworkManager = app.ys.sift.service.TrustedNetworkManager(this, appPreferences).also {
            it.start()
        }

        // Context-aware auto-profiles: network changes apply routing/filter profiles.
        autoProfileManager = app.ys.sift.service.AutoProfileManager(this, appPreferences) {
            runCatching {
                org.koin.core.context.GlobalContext.getOrNull()
                    ?.getOrNull<app.ys.sift.data.repository.PlatformRepository>()
                    ?.requestRestart()
            }
        }.also { it.start() }
    }

    @Suppress("DEPRECATION")
    override fun onTrimMemory(level: Int) {
        super.onTrimMemory(level)
        app.ys.sift.ui.component.AppIconCache.trimMemory(level)
        if (level >= TRIM_MEMORY_MODERATE || level == TRIM_MEMORY_RUNNING_CRITICAL) {
            app.ys.sift.service.IpDomainResolver.clear()
            app.ys.sift.ui.browser.interceptor.BrowserAdBlocker.clearTransientCaches()
        }
    }

    override fun onLowMemory() {
        super.onLowMemory()
        app.ys.sift.ui.component.AppIconCache.clear()
        app.ys.sift.service.IpDomainResolver.clear()
        app.ys.sift.ui.browser.interceptor.BrowserAdBlocker.clearTransientCaches()
    }

    override fun onTerminate() {
        trustedNetworkManager?.stop()
        autoProfileManager?.stop()
        super.onTerminate()
    }
}
