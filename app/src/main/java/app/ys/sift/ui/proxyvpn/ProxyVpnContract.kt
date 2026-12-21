package app.ys.sift.ui.proxyvpn

import android.net.Uri
import app.ys.sift.data.entities.WireGuardProfile
import app.ys.sift.utils.NodePingResult
import app.ys.shared.data.entities.ProxyProfile
import app.ys.shared.data.entities.ProxySubscription
import app.ys.shared.data.entities.ShadowsocksProfile

data class ProxyVpnUiState(
    val selectedTab: Int = 0,
    val isProxyActive: Boolean = false,
    val activeProxyType: String = "",
    val preferredIPType: String = "",
    val wgProfiles: List<WireGuardProfile> = emptyList(),
    val activeWgProfileId: String? = null,
    val isLoadingWg: Boolean = false,
    val proxyProfiles: List<ProxyProfile> = emptyList(),
    val proxySubscriptions: List<ProxySubscription> = emptyList(),
    val ssProfiles: List<ShadowsocksProfile> = emptyList(),
    val activeSsProfileId: String? = null,
    val error: String? = null,
    val pingResults: Map<String, NodePingResult> = emptyMap(),
    val wgPingResults: Map<String, NodePingResult> = emptyMap(),
    val isPingingAll: Boolean = false,
    val isPingingAllWg: Boolean = false,
)

sealed interface ProxyVpnUiIntent {
    data class SelectTab(val index: Int) : ProxyVpnUiIntent
    data object ToggleProxyVpn : ProxyVpnUiIntent
    data class SetPreferredIPType(val type: String) : ProxyVpnUiIntent
    data object RefreshNetworkAndIp : ProxyVpnUiIntent
    data object ClearError : ProxyVpnUiIntent
    data class SetActiveWireGuardProfile(val id: String) : ProxyVpnUiIntent
    data class ImportWireGuardFromUri(val uri: Uri) : ProxyVpnUiIntent
    data class RenameWireGuardProfile(val id: String, val newName: String) : ProxyVpnUiIntent
    data class DeleteWireGuardProfile(val id: String) : ProxyVpnUiIntent
    data class SetActiveProxyProfile(val id: String) : ProxyVpnUiIntent
    data class RenameProxyProfile(val id: String, val newName: String) : ProxyVpnUiIntent
    data class DeleteProxyProfile(val id: String) : ProxyVpnUiIntent
    data class SaveProxyNodeLink(val rawUri: String) : ProxyVpnUiIntent
    data class UpdateSubscription(val subscription: ProxySubscription? = null) : ProxyVpnUiIntent
    data object UpdateAllSubscriptions : ProxyVpnUiIntent
    data class DeleteSubscription(val id: String, val deleteNodes: Boolean = true) : ProxyVpnUiIntent
    data object RemoveDuplicates : ProxyVpnUiIntent
    data class SetExcludeLan(val enabled: Boolean) : ProxyVpnUiIntent
    data class SetAllowAppBypass(val enabled: Boolean) : ProxyVpnUiIntent
    data class SetSplitDnsZones(val zones: String) : ProxyVpnUiIntent
    data object PingAll : ProxyVpnUiIntent
    data class ConnectTor(val host: String, val port: String) : ProxyVpnUiIntent
    data object DisconnectTor : ProxyVpnUiIntent
    data object OpenOrInstallOrbot : ProxyVpnUiIntent
}

typealias ProxyVpnUiEffect = ProxyVpnUiEvent
