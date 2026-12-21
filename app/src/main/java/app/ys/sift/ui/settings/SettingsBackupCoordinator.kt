package app.ys.sift.ui.settings

import android.net.Uri
import app.ys.sift.R
import app.ys.sift.data.dao.ConfigDao
import app.ys.shared.data.dao.CustomDnsRuleDao
import app.ys.shared.data.dao.FilterListDao
import app.ys.shared.data.dao.FirewallRuleDao
import app.ys.shared.data.dao.WhitelistDomainDao
import app.ys.sift.data.datastore.AppPreferences
import app.ys.sift.data.repository.PlatformRepository
import app.ys.sift.data.repository.FilterListRepository
import app.ys.sift.ui.event.UiEvent
import app.ys.sift.ui.event.toast
import app.ys.sift.utils.EncryptedBackupPassphraseRequiredException
import app.ys.sift.utils.SettingsBackupManager
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.withContext
import org.koin.java.KoinJavaComponent
import timber.log.Timber
import javax.crypto.AEADBadTagException

/** Handles settings export/import with optional AES-GCM encryption and fallback storage resolution. */
internal class SettingsBackupCoordinator(
    private val platform: PlatformRepository,
    private val appPrefs: AppPreferences,
    private val filterRepo: FilterListRepository,
    private val whitelistDomainDao: WhitelistDomainDao,
    private val filterListDao: FilterListDao,
    private val customDnsRuleDao: CustomDnsRuleDao,
    private val firewallRuleDao: FirewallRuleDao,
    private val providedBackupManager: SettingsBackupManager?,
) {
    suspend fun export(
        uri: Uri?,
        passphrase: String?,
        events: MutableSharedFlow<UiEvent>,
    ) {
        try {
            val targetUri = withContext(Dispatchers.IO) {
                platform.resolveExportTargetUri(
                    uri = uri,
                    defaultFileName = "sift_settings.json",
                    mimeType = "application/json"
                )
            }
            resolveManager().exportBackup(targetUri, passphrase)
            events.toast(R.string.filter_settings_export)
        } catch (e: Exception) {
            Timber.e(e, "Export settings failed, attempting Downloads fallback")
            if (uri != null) {
                try {
                    val fallbackUri = withContext(Dispatchers.IO) {
                        platform.resolveDownloadsUri(
                            fileName = "sift_settings.json",
                            mimeType = "application/json"
                        )
                    }
                    resolveManager().exportBackup(fallbackUri, passphrase)
                    events.toast(R.string.filter_settings_export)
                    return
                } catch (e2: Exception) {
                    Timber.e(e2, "Fallback to Downloads also failed")
                }
            }
            events.toast(R.string.filter_export_failed, listOf("${e.message}"))
        }
    }

    /** Returns `true` if import succeeded, `false` if a passphrase prompt is needed or decryption failed. */
    suspend fun import(
        uri: Uri,
        passphrase: String?,
        events: MutableSharedFlow<UiEvent>,
        onRequirePassphrase: (wrongPassphrase: Boolean) -> Unit,
        onSuccess: () -> Unit,
    ) {
        try {
            resolveManager().importBackup(uri, passphrase)
            events.toast(R.string.filter_settings_imported)
            onSuccess()
        } catch (_: EncryptedBackupPassphraseRequiredException) {
            onRequirePassphrase(passphrase != null)
        } catch (e: AEADBadTagException) {
            Timber.w(e, "Invalid passphrase for encrypted backup")
            onRequirePassphrase(true)
        } catch (e: Exception) {
            Timber.e(e, "Import settings failed for URI: %s", uri)
            events.toast(R.string.filter_import_failed, listOf("${e.message}"))
        }
    }

    private fun resolveManager(): SettingsBackupManager {
        providedBackupManager?.let { return it }
        val configDao = try {
            KoinJavaComponent.get<ConfigDao>(ConfigDao::class.java)
        } catch (_: Exception) {
            platform.configDao()
        }
        return platform.createBackupManager(
            appPrefs = appPrefs,
            filterListDao = filterListDao,
            whitelistDomainDao = whitelistDomainDao,
            customDnsRuleDao = customDnsRuleDao,
            firewallRuleDao = firewallRuleDao,
            configDao = configDao,
            filterRepo = filterRepo
        )
    }
}
