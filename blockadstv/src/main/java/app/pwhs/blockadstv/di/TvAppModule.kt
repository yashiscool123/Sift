package app.pwhs.blockadstv.di

import app.pwhs.blockadstv.data.TvDatabase
import app.pwhs.blockadstv.data.datastore.TvPreferences
import app.pwhs.blockadstv.data.remote.FilterDownloadManager
import app.pwhs.blockadstv.data.repository.FilterListRepository
import app.pwhs.blockadstv.ui.screens.home.TvHomeViewModel
import app.pwhs.blockadstv.ui.screens.mlclassifier.TvMlClassifierViewModel
import app.pwhs.shared.ml.MlClassifierSettings
import app.pwhs.shared.ml.MlDomainClassifier
import io.ktor.client.HttpClient
import io.ktor.client.engine.cio.CIO
import io.ktor.client.engine.cio.endpoint
import org.koin.android.ext.koin.androidContext
import org.koin.core.module.dsl.viewModel
import org.koin.dsl.module
import kotlinx.coroutines.launch

val tvAppModule = module {
    // HTTP client
    single {
        HttpClient(CIO) {
            engine {
                requestTimeout = 60_000
                endpoint {
                    connectTimeout = 30_000
                }
            }
        }
    }

    // Database
    single { TvDatabase.getInstance(androidContext()) }
    single { get<TvDatabase>().dnsLogDao() }
    single { get<TvDatabase>().filterListDao() }
    single { get<TvDatabase>().whitelistDomainDao() }
    single { get<TvDatabase>().customDnsRuleDao() }
    single { get<TvDatabase>().firewallRuleDao() }
    single { get<TvDatabase>().portRuleDao() }

    // Firewall
    single { app.pwhs.blockadstv.service.TvFirewallManager(get()) }
    single { app.pwhs.blockadstv.service.portrules.PortFirewallManager(androidContext(), get(), get()) }

    // Preferences
    single { TvPreferences(androidContext()) }

    // Repositories
    single {
        val mlPrefs = get<TvPreferences>().ml
        val scope = kotlinx.coroutines.CoroutineScope(kotlinx.coroutines.SupervisorJob() + kotlinx.coroutines.Dispatchers.IO)
        MlDomainClassifier().also { classifier ->
            var saveJob: kotlinx.coroutines.Job? = null
            fun scheduleSave() {
                val encoded = classifier.allDynamicRulesSnapshot().map { it.encode() }.toSet()
                val dismissed = classifier.dismissedDomainsSnapshot()
                saveJob?.cancel()
                saveJob = scope.launch {
                    kotlinx.coroutines.delay(1_500)
                    mlPrefs.setDynamicRules(encoded)
                    mlPrefs.setDismissedRules(dismissed)
                }
            }
            classifier.rulesChangedListener = { scheduleSave() }
            classifier.dismissedChangedListener = { scheduleSave() }
        }
    }
    single { MlClassifierSettings(prefs = get<TvPreferences>().ml, classifier = get()) }
    single { FilterDownloadManager(androidContext(), get()) }
    single {
        FilterListRepository(
            context = androidContext(),
            filterListDao = get(),
            client = get(),
            downloadManager = get(),
            mlPrefs = get<TvPreferences>().ml,
            mlClassifier = get()
        )
    }
    single { app.pwhs.blockadstv.utils.SubscriptionManager(get(), get()) }

    // ViewModels
    viewModel { TvHomeViewModel(get(), get(), get()) }
    viewModel { app.pwhs.blockadstv.ui.screens.proxy.ProxyViewModel(get(), get()) }
    viewModel { app.pwhs.blockadstv.ui.screens.firewall.PortRulesViewModel(get(), get(), get()) }
    viewModel { TvMlClassifierViewModel(settings = get(), classifier = get()) }
}
