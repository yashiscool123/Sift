package app.pwhs.blockads.data.repository

import app.pwhs.blockads.data.datastore.AppPreferences
import app.pwhs.blockads.service.AdBlockVpnService
import app.pwhs.blockads.service.RootProxyService
import app.pwhs.blockads.service.VpnState
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.first

/**
 * Captures routing preferences around a catalog connect and restores them when the
 * post-connect internet check fails, so a bad server never leaves the device without internet.
 */
internal class VpnCatalogConnectGuard(
    private val appPrefs: AppPreferences,
    private val platform: PlatformRepository,
) {
    data class Snapshot(
        val routingMode: String,
        val proxyType: String,
        val proxyProfileId: String?,
        val wgProfileId: String?,
        val ssProfileId: String?,
        val httpsFiltering: Boolean,
    )

    suspend fun capture(): Snapshot = Snapshot(
        routingMode = appPrefs.getRoutingModeSnapshot(),
        proxyType = appPrefs.getActiveProxyTypeSnapshot(),
        proxyProfileId = appPrefs.activeProxyProfileId.first(),
        wgProfileId = appPrefs.wgActiveProfileId.first(),
        ssProfileId = appPrefs.activeSsProfileId.first(),
        httpsFiltering = appPrefs.getHttpsFilteringEnabledSnapshot(),
    )

    suspend fun awaitVerifiedConnection(timeoutMs: Long = 20_000L): Boolean {
        delay(1_500L)
        val deadline = System.currentTimeMillis() + timeoutMs
        while (System.currentTimeMillis() < deadline) {
            if (AdBlockVpnService.isRunning || RootProxyService.isRunning) return true
            val vpnState = AdBlockVpnService.state.value
            val rootState = RootProxyService.state.value
            if (vpnState == VpnState.STOPPED && rootState == VpnState.STOPPED) return false
            if (vpnState == VpnState.STOPPING || rootState == VpnState.STOPPING) {
                delay(400L)
                val vpnNow = AdBlockVpnService.state.value
                val rootNow = RootProxyService.state.value
                if (vpnNow == VpnState.STOPPED && rootNow == VpnState.STOPPED) return false
            }
            delay(250L)
        }
        return AdBlockVpnService.isRunning || RootProxyService.isRunning
    }

    suspend fun restore(snapshot: Snapshot, wasActive: Boolean) {
        appPrefs.setRoutingMode(snapshot.routingMode)
        appPrefs.setActiveProxyType(snapshot.proxyType)
        snapshot.proxyProfileId?.let { appPrefs.setActiveProxyProfileId(it) }
        snapshot.ssProfileId?.let { appPrefs.setActiveSsProfileId(it) }
        snapshot.wgProfileId?.let { appPrefs.setActiveWgProfile(it) }
        if (snapshot.httpsFiltering) appPrefs.setHttpsFilteringEnabled(true)
        if (wasActive) {
            platform.requestStart()
        } else {
            platform.stopVpn()
        }
    }
}
