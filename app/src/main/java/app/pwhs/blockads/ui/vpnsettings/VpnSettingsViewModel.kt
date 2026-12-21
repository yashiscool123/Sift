package app.pwhs.blockads.ui.vpnsettings

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import app.pwhs.blockads.data.repository.PlatformRepository
import app.pwhs.blockads.data.datastore.AppPreferences
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asSharedFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.launchIn
import kotlinx.coroutines.flow.onEach
import kotlinx.coroutines.launch

class VpnSettingsViewModel(
    private val platform: PlatformRepository,
    private val appPrefs: AppPreferences
) : ViewModel() {

    private val _uiState = MutableStateFlow(VpnSettingsUiState())
    val uiState: StateFlow<VpnSettingsUiState> = _uiState.asStateFlow()

    private val _effects = MutableSharedFlow<VpnSettingsUiEffect>()
    val effects: SharedFlow<VpnSettingsUiEffect> = _effects.asSharedFlow()

    init {
        combine(
            combine(appPrefs.preferredIPType, appPrefs.excludeLan, appPrefs.allowAppBypass) { ipType, excludeLan, allowAppBypass ->
                Triple(ipType, excludeLan, allowAppBypass)
            },
            combine(
                appPrefs.splitDnsZones,
                appPrefs.blockWebRtcLeak,
                appPrefs.blockLocalDiscovery,
                appPrefs.blockDohBypass,
                appPrefs.wgScopedApps
            ) { splitDns, webRtc, localDiscovery, dohBypass, scopedApps ->
                ScopedDnsState(splitDns, webRtc, localDiscovery, dohBypass, scopedApps)
            }
        ) { (ipType, excludeLan, allowAppBypass), scoped ->
            VpnSettingsUiState(
                preferredIPType = ipType,
                excludeLan = excludeLan,
                allowAppBypass = allowAppBypass,
                splitDnsZones = scoped.splitDns,
                blockWebRtcLeak = scoped.webRtc,
                blockLocalDiscovery = scoped.localDiscovery,
                blockDohBypass = scoped.dohBypass,
                wgScopedApps = scoped.scopedApps
            )
        }.onEach { state ->
            _uiState.value = state
        }.launchIn(viewModelScope)
    }

    fun sendIntent(intent: VpnSettingsUiIntent) {
        viewModelScope.launch {
            when (intent) {
                is VpnSettingsUiIntent.SetPreferredIPType -> {
                    appPrefs.setPreferredIPType(intent.type)
                }
                is VpnSettingsUiIntent.SetExcludeLan -> {
                    appPrefs.setExcludeLan(intent.enabled)
                    requestVpnRestart()
                }
                is VpnSettingsUiIntent.SetAllowAppBypass -> {
                    appPrefs.setAllowAppBypass(intent.enabled)
                    requestVpnRestart()
                }
                is VpnSettingsUiIntent.SetSplitDnsZones -> {
                    appPrefs.setSplitDnsZones(intent.zones)
                }
                is VpnSettingsUiIntent.SetBlockWebRtcLeak -> {
                    appPrefs.setBlockWebRtcLeak(intent.enabled)
                }
                is VpnSettingsUiIntent.SetBlockLocalDiscovery -> {
                    appPrefs.setBlockLocalDiscovery(intent.enabled)
                    requestVpnRestart()
                }
                is VpnSettingsUiIntent.SetBlockDohBypass -> {
                    appPrefs.setBlockDohBypass(intent.enabled)
                }
                is VpnSettingsUiIntent.SetWgScopedApps -> {
                    appPrefs.setWgScopedApps(intent.packages)
                    requestVpnRestart()
                }
            }
        }
    }

    private data class ScopedDnsState(
        val splitDns: String,
        val webRtc: Boolean,
        val localDiscovery: Boolean,
        val dohBypass: Boolean,
        val scopedApps: Set<String>
    )

    private fun requestVpnRestart() {
        platform.requestRestart()
    }
}
