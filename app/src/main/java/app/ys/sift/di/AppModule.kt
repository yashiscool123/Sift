package app.ys.sift.di

import app.ys.sift.BuildConfig
import app.ys.sift.data.AppDatabase
import app.ys.shared.data.dao.FirewallRuleDao
import app.ys.sift.data.datastore.AppPreferences
import app.ys.shared.ml.MlClassifierSettings
import app.ys.shared.ml.MlDomainClassifier
import app.ys.sift.data.remote.FilterDownloadManager
import app.ys.sift.data.remote.api.CustomFilterApi
import app.ys.sift.data.repository.CustomFilterManager
import app.ys.sift.data.repository.FilterListRepository
import app.ys.sift.data.repository.FilterCatalogRepository
import app.ys.sift.data.repository.PlatformRepository
import app.ys.sift.data.repository.ProxyFreeOnlyRepository
import app.ys.sift.data.repository.PublicProxyFeedRepository
import app.ys.sift.data.repository.PublicVpnListRepository
import app.ys.sift.data.repository.VpnCatalogRepository
import app.ys.sift.data.repository.VpnCatalogSyncManager
import app.ys.sift.data.repository.X4BNetRepository
import app.ys.sift.service.tailscale.TailscalePeerNotifier
import app.ys.sift.ui.dnsprovider.DnsProviderViewModel
import app.ys.sift.ui.filter.detail.FilterDetailViewModel
import app.ys.sift.ui.filter.overlap.FilterOverlapViewModel
import app.ys.sift.ui.filter.FilterSetupViewModel
import app.ys.sift.ui.home.HomeViewModel
import app.ys.sift.ui.logs.LogViewModel
import app.ys.sift.ui.mlclassifier.MlClassifierViewModel
import app.ys.sift.ui.onboarding.OnboardingViewModel
import app.ys.sift.ui.appearance.AppearanceViewModel
import app.ys.sift.ui.settings.SettingsViewModel
import app.ys.sift.ui.statistics.StatisticsViewModel
import app.ys.sift.ui.appmanagement.AppManagementViewModel
import app.ys.sift.ui.domainrules.DomainRulesViewModel
import app.ys.sift.ui.firewall.FirewallViewModel
import app.ys.sift.ui.splash.SplashViewModel
import app.ys.sift.ui.wireguard.WireGuardEditViewModel
import app.ys.sift.ui.wireguard.WireGuardImportViewModel
import app.ys.sift.ui.proxyvpn.ProxyVpnViewModel
import app.ys.sift.ui.vpncatalog.VpnCatalogViewModel
import app.ys.sift.ui.httpsfiltering.HttpsFilteringViewModel
import app.ys.sift.ui.httpsfiltering.wizard.CertInstallationWizardViewModel
import io.ktor.client.HttpClient
import io.ktor.client.engine.cio.CIO
import io.ktor.client.engine.cio.endpoint
import io.ktor.client.plugins.HttpTimeout
import io.ktor.client.plugins.logging.LogLevel
import io.ktor.client.plugins.logging.Logger
import io.ktor.client.plugins.logging.Logging
import kotlinx.coroutines.launch
import org.koin.android.ext.koin.androidApplication
import org.koin.android.ext.koin.androidContext
import org.koin.core.module.dsl.viewModel
import org.koin.dsl.module
import timber.log.Timber

val appModule = module {

    // HTTP Client
    single {
        HttpClient(CIO) {
            engine {
                requestTimeout = 60_000
                endpoint {
                    connectTimeout = 10_000
                }
            }

            install(Logging) {
                logger = object : Logger {
                    override fun log(message: String) {
                        Timber.d(message)
                    }
                }
                val logLevel = if (BuildConfig.DEBUG) LogLevel.INFO else LogLevel.NONE
                level = logLevel
            }

            install(HttpTimeout) {
                requestTimeoutMillis = 60_000
                connectTimeoutMillis = 10_000
            }

            install(io.ktor.client.plugins.websocket.WebSockets)
        }
    }

    // DNS Clients (Removed - now handled by Go tunnel)

    // Database
    single { AppDatabase.getInstance(androidContext()) }
    single { get<AppDatabase>().dnsLogDao() }
    single { get<AppDatabase>().filterListDao() }
    single { get<AppDatabase>().whitelistDomainDao() }
    single { get<AppDatabase>().dnsErrorDao() }
    single { get<AppDatabase>().customDnsRuleDao() }
    single { get<AppDatabase>().configDao() }
    single { get<AppDatabase>().firewallRuleDao() }
    single { get<AppDatabase>().elementRuleDao() }
    single { get<AppDatabase>().portRuleDao() }
    single { get<AppDatabase>().vpnServerDao() }

    // Preferences
    single { AppPreferences(androidContext()) }
    single { PlatformRepository(androidContext()) }
    single { TailscalePeerNotifier(androidContext()) }

    // Interactive firewall prompt
    single { app.ys.sift.service.FirewallPromptManager(androidContext(), get()) }

    // Port-level firewall (port rules -> engine ruleset lines)
    single {
        app.ys.sift.service.portrules.PortFirewallManager(
            context = androidContext(),
            dao = get(),
            prefs = get<AppPreferences>().portFirewall
        )
    }

    // Repository
    single {
        val mlPrefs = get<AppPreferences>().ml
        MlDomainClassifier().also { classifier ->
            var saveJob: kotlinx.coroutines.Job? = null
            fun scheduleSave() {
                val encoded = classifier.allDynamicRulesSnapshot().map { it.encode() }.toSet()
                val dismissed = classifier.dismissedDomainsSnapshot()
                saveJob?.cancel()
                saveJob = app.ys.sift.utils.AppScope.io.launch {
                    kotlinx.coroutines.delay(1_500)
                    mlPrefs.setDynamicRules(encoded)
                    mlPrefs.setDismissedRules(dismissed)
                }
            }
            classifier.rulesChangedListener = { scheduleSave() }
            classifier.dismissedChangedListener = { scheduleSave() }
        }
    }
    single { MlClassifierSettings(prefs = get<AppPreferences>().ml, classifier = get()) }
    single { FilterDownloadManager(androidContext(), get()) }
    single {
        FilterListRepository(
            context = androidContext(),
            filterListDao = get(),
            whitelistDomainDao = get(),
            customDnsRuleDao = get(),
            client = get(),
            downloadManager = get(),
            appPreferences = get(),
            mlClassifier = get()
        )
    }
    single { CustomFilterApi(get()) }
    single { FilterCatalogRepository(get()) }
    single {
        VpnCatalogRepository(
            context = androidContext(),
            client = get(),
            dao = get(),
            appPrefs = get(),
            platform = get()
        )
    }
    single { PublicVpnListRepository(client = get(), dao = get()) }
    single { ProxyFreeOnlyRepository(client = get(), dao = get()) }
    single { PublicProxyFeedRepository(client = get(), dao = get()) }
    single { X4BNetRepository(context = androidContext(), client = get()) }
    single {
        VpnCatalogSyncManager(
            repository = get(),
            publicVpnListRepository = get(),
            proxyFreeOnlyRepository = get(),
            publicFeedRepository = get(),
            x4BNetRepository = get()
        )
    }
    single {
        CustomFilterManager(
            context = androidContext(),
            client = get(),
            filterListDao = get(),
            customFilterApi = get()
        )
    }

    // Browser Dynamic Rules & Search Suggestions
    single { app.ys.sift.ui.browser.rules.BrowserRuleStorage(androidContext()) }
    single<app.ys.sift.ui.browser.rules.BrowserRuleRepository> {
        app.ys.sift.ui.browser.rules.BrowserRuleRepositoryImpl(
            storage = get(),
            client = get()
        )
    }
    single<app.ys.sift.ui.browser.data.SearchSuggestionRepository> {
        app.ys.sift.ui.browser.data.SearchSuggestionRepositoryImpl(
            client = get()
        )
    }

    // GeoIP Database Manager
    single {
        app.ys.sift.data.geoip.GeoIpManager(
            context = androidContext(),
            client = get()
        )
    }

    // ViewModels
    viewModel {
        HomeViewModel(
            platform = get(),
            appPrefs = get(),
            dnsLogDao = get(),
            filterRepo = get(),
            filterListDao = get(),
            whitelistDomainDao = get(),
            customDnsRuleDao = get()
        )
    }
    viewModel { StatisticsViewModel(dnsLogDao = get(), filterListDao = get()) }
    viewModel {
        LogViewModel(
            dnsLogDao = get(),
            filterListDao = get(),
            whitelistDomainDao = get(),
            customDnsRuleDao = get(),
            filterListRepository = get(),
            appPrefs = get(),
            platform = get(),
            firewallRuleDao = get()
        )
    }
    single {
        app.ys.sift.utils.SettingsBackupManager(
            context = androidApplication(),
            appPrefs = get(),
            filterListDao = get(),
            whitelistDomainDao = get(),
            customDnsRuleDao = get(),
            firewallRuleDao = get(),
            configDao = get(),
            filterRepo = get(),
            vpnServerDao = get()
        )
    }
    viewModel {
        SettingsViewModel(
            appPrefs = get(),
            filterRepo = get(),
            dnsLogDao = get(),
            whitelistDomainDao = get(),
            filterListDao = get(),
            customDnsRuleDao = get(),
            firewallRuleDao = get(),
            backupManager = get(),
            platform = get()
        )
    }
    viewModel {
        FilterSetupViewModel(
            filterRepo = get(),
            filterListDao = get(),
            customFilterManager = get(),
            platform = get(),
            appPreferences = get(),
            filterCatalog = get()
        )
    }
    viewModel { (filterId: Long) ->
        FilterDetailViewModel(
            filterId = filterId,
            filterListDao = get(),
            dnsLogDao = get(),
            filterRepo = get(),
            platform = get(),
            customFilterManager = get()
        )
    }
    viewModel {
        app.ys.sift.ui.trustednetworks.TrustedNetworksViewModel(
            appPrefs = get(),
            platform = get()
        )
    }
    viewModel {
        DnsProviderViewModel(
            appPrefs = get(),
            platform = get()
        )
    }
    viewModel {
        AppManagementViewModel(
            appPrefs = get(),
            dnsLogDao = get(),
            platform = get(),
        )
    }
    viewModel {
        OnboardingViewModel(
            appPrefs = get(),
            platform = get()
        )
    }
    viewModel {
        FirewallViewModel(
            appPrefs = get(),
            firewallRuleDao = get(),
            promptManager = get(),
            platform = get()
        )
    }
    viewModel {
        app.ys.sift.ui.firewall.ports.PortRulesViewModel(
            appPrefs = get(),
            portRuleDao = get(),
            portFirewall = get(),
            platform = get()
        )
    }
    viewModel {
        app.ys.sift.ui.firewall.prompt.FirewallPromptViewModel(
            promptManager = get(),
            platform = get()
        )
    }
    viewModel {
        AppearanceViewModel(
            appPrefs = get(),
            platform = get()
        )
    }
    viewModel {
        SplashViewModel(
            appPrefs = get(),
        )
    }
    viewModel {
        FilterOverlapViewModel(
            filterListDao = get(),
            platform = get()
        )
    }
    viewModel {
        DomainRulesViewModel(
            whitelistDomainDao = get(),
            customDnsRuleDao = get(),
            filterRepo = get(),
            appPrefs = get(),
            platform = get()
        )
    }
    viewModel {
        WireGuardImportViewModel(
            platform = get()
        )
    }
    viewModel {
        ProxyVpnViewModel(
            platform = get()
        )
    }
    viewModel {
        VpnCatalogViewModel(
            repository = get(),
            syncManager = get()
        )
    }
    viewModel {
        app.ys.sift.ui.vpnsettings.VpnSettingsViewModel(
            platform = get(),
            appPrefs = get()
        )
    }
    viewModel {
        WireGuardEditViewModel(
            platform = get()
        )
    }
    viewModel {
        app.ys.sift.ui.proxyvpn.edit.ProxyEditViewModel(
            platform = get(),
            appPrefs = get()
        )
    }
    viewModel {
        HttpsFilteringViewModel(
            platform = get()
        )
    }
    viewModel {
        CertInstallationWizardViewModel(
            platform = get()
        )
    }
    viewModel {
        app.ys.sift.ui.browser.BrowserViewModel(
            platform = get(),
            ruleRepository = get(),
            suggestionRepository = get(),
            elementRuleDao = get(),
            appPrefs = get()
        )
    }
    viewModel {
        app.ys.sift.ui.browser.elementrules.ElementRulesViewModel(
            platform = get(),
            elementRuleDao = get()
        )
    }
    viewModel {
        app.ys.sift.ui.settings.geoip.GeoIpViewModel(
            platform = get(),
            geoIpManager = get(),
            appPreferences = get()
        )
    }
    viewModel {
        MlClassifierViewModel(
            settings = get(),
            classifier = get()
        )
    }

    // DNS Leak Test
    single<app.ys.sift.data.repository.DnsLeakRepository> {
        app.ys.sift.data.repository.DnsLeakRepositoryImpl(
            client = get(),
            appPrefs = get(),
        )
    }
    viewModel {
        app.ys.sift.ui.dnsprovider.leak.DnsLeakTestViewModel(
            dnsLeakRepository = get()
        )
    }
    viewModel {
        app.ys.sift.ui.tailscale.TailscaleViewModel(
            platform = get(),
            tailscalePeerNotifier = get()
        )
    }
}

