package app.ys.sift.ui.onboarding

import app.ys.sift.data.datastore.AppPreferences
import app.ys.shared.data.entities.DnsProtocol
import app.ys.sift.data.entities.DnsProvider
import app.ys.sift.data.entities.DnsProviders
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import app.ys.sift.data.repository.PlatformRepository

class OnboardingViewModel(
    private val appPrefs: AppPreferences,
    private val platform: PlatformRepository
) : ViewModel() {

    private val _selectedDnsProvider = MutableStateFlow(DnsProviders.SYSTEM)
    val selectedDnsProvider: StateFlow<DnsProvider> = _selectedDnsProvider.asStateFlow()

    val uiState: StateFlow<OnboardingUiState> = selectedDnsProvider
        .map { OnboardingUiState(selectedDnsProvider = it) }
        .stateIn(viewModelScope, SharingStarted.WhileSubscribed(5000), OnboardingUiState(DnsProviders.SYSTEM))

    fun onIntent(intent: OnboardingUiIntent) {
        when (intent) {
            is OnboardingUiIntent.SelectDnsProvider -> selectDnsProvider(intent.provider)
            is OnboardingUiIntent.SetCrashReportingEnabled -> setCrashReportingEnabled(intent.enabled)
            OnboardingUiIntent.Complete -> viewModelScope.launch { completeOnboarding() }
        }
    }

    fun selectDnsProvider(provider: DnsProvider) {
        _selectedDnsProvider.value = provider
    }

    fun setCrashReportingEnabled(enabled: Boolean) {
        viewModelScope.launch {
            appPrefs.setCrashReportingEnabled(enabled)
            // also toggle it immediately so it starts or stops
            platform.setCrashReportingEnabled(enabled)
        }
    }

    suspend fun completeOnboarding() {
        // Save DNS provider
        val provider = _selectedDnsProvider.value
        val fallbackProvider = selectFallbackDns(provider)
        appPrefs.setDnsProviderId(provider.id)
        val resolvedUpstream = if (provider.id == DnsProviders.SYSTEM.id) {
            platform.resolveSystemDnsPair(fallbackProvider.ipAddress).first
        } else {
            provider.ipAddress
        }
        appPrefs.setUpstreamDns(resolvedUpstream)

        // Set protocol based on provider capabilities
        if (provider.dohUrl != null) {
            if (provider.dohUrl.startsWith("quic://", ignoreCase = true)) {
                appPrefs.setDnsProtocol(DnsProtocol.DOQ)
            } else {
                appPrefs.setDnsProtocol(DnsProtocol.DOH)
            }
            appPrefs.setDohUrl(provider.dohUrl)
        } else {
            appPrefs.setDnsProtocol(DnsProtocol.PLAIN)
        }

        appPrefs.setFallbackDns(fallbackProvider.ipAddress)

        // Mark onboarding as completed
        appPrefs.setOnboardingCompleted(true)
    }

    companion object {
        /**
         * Select a fallback DNS provider different from the primary one.
         * Uses privacy-friendly Quad9 ↔ AdGuard pairing for standard fallbacks.
         */
        internal fun selectFallbackDns(primary: DnsProvider): DnsProvider {
            return when (primary.id) {
                DnsProviders.QUAD9.id -> DnsProviders.QUAD9_DOQ
                DnsProviders.QUAD9_DOQ.id -> DnsProviders.QUAD9
                DnsProviders.DNSBUNKER.id -> DnsProviders.DNSBUNKER_DOQ
                DnsProviders.DNSBUNKER_DOQ.id -> DnsProviders.DNSBUNKER
                DnsProviders.CLOUDFLARE.id -> DnsProviders.CLOUDFLARE_ODOH
                DnsProviders.CLOUDFLARE_ODOH.id -> DnsProviders.CLOUDFLARE
                DnsProviders.OPENDNS.id -> DnsProviders.OPENDNS_FAMILY
                DnsProviders.OPENDNS_FAMILY.id -> DnsProviders.OPENDNS
                DnsProviders.SYSTEM.id -> DnsProviders.QUAD9
                else -> DnsProviders.ALL_PROVIDERS.firstOrNull {
                    it.id != primary.id && it.id != DnsProviders.SYSTEM.id
                } ?: DnsProviders.QUAD9
            }
        }
    }
}
