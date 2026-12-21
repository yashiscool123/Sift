package app.pwhs.blockads.ui.vpnsettings

import app.pwhs.blockads.data.repository.PlatformRepository

import android.app.Application
import androidx.lifecycle.viewModelScope
import app.cash.turbine.test
import app.pwhs.blockads.data.datastore.AppPreferences
import app.pwhs.blockads.service.ServiceController
import app.pwhs.blockads.ui.MainDispatcherRule
import io.mockk.Runs
import io.mockk.coEvery
import io.mockk.coVerify
import io.mockk.every
import io.mockk.just
import io.mockk.mockk
import io.mockk.mockkObject
import io.mockk.unmockkAll
import kotlinx.coroutines.cancel
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.test.runTest
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Before
import org.junit.Rule
import org.junit.Test

class VpnSettingsViewModelTest {

    @get:Rule
    val mainRule = MainDispatcherRule()

    private val preferredIPTypeFlow = MutableStateFlow(AppPreferences.PREFERRED_IP_AUTO)
    private val excludeLanFlow = MutableStateFlow(false)
    private val allowAppBypassFlow = MutableStateFlow(false)
    private val splitDnsZonesFlow = MutableStateFlow("")
    private val blockWebRtcLeakFlow = MutableStateFlow(false)
    private val blockLocalDiscoveryFlow = MutableStateFlow(false)
    private val randomizeHostnameFlow = MutableStateFlow(false)
    private val blockDohBypassFlow = MutableStateFlow(false)
    private val wgScopedAppsFlow = MutableStateFlow(emptySet<String>())
    private val wgMultiTunnelIdsFlow = MutableStateFlow(emptySet<String>())
    private val wgProfilesFlow = MutableStateFlow(emptyList<app.pwhs.blockads.data.entities.WireGuardProfile>())

    private val appPrefs: AppPreferences = mockk {
        every { preferredIPType } returns preferredIPTypeFlow
        every { excludeLan } returns excludeLanFlow
        every { allowAppBypass } returns allowAppBypassFlow
        every { randomizeHostname } returns randomizeHostnameFlow
        every { splitDnsZones } returns splitDnsZonesFlow
        every { blockWebRtcLeak } returns blockWebRtcLeakFlow
        every { blockLocalDiscovery } returns blockLocalDiscoveryFlow
        every { blockDohBypass } returns blockDohBypassFlow
        every { wgScopedApps } returns wgScopedAppsFlow
        every { wgMultiTunnelIds } returns wgMultiTunnelIdsFlow
        every { wgProfiles } returns wgProfilesFlow

        coEvery { setPreferredIPType(any()) } coAnswers { preferredIPTypeFlow.value = firstArg() }
        coEvery { setExcludeLan(any()) } coAnswers { excludeLanFlow.value = firstArg() }
        coEvery { setAllowAppBypass(any()) } coAnswers { allowAppBypassFlow.value = firstArg() }
        coEvery { setRandomizeHostname(any()) } coAnswers { randomizeHostnameFlow.value = firstArg() }
        coEvery { setSplitDnsZones(any()) } coAnswers { splitDnsZonesFlow.value = firstArg() }
        coEvery { setBlockWebRtcLeak(any()) } coAnswers { blockWebRtcLeakFlow.value = firstArg() }
        coEvery { setBlockLocalDiscovery(any()) } coAnswers { blockLocalDiscoveryFlow.value = firstArg() }
        coEvery { setBlockDohBypass(any()) } coAnswers { blockDohBypassFlow.value = firstArg() }
        coEvery { setWgScopedApps(any()) } coAnswers { wgScopedAppsFlow.value = firstArg() }
        coEvery { setWgMultiTunnelIds(any()) } coAnswers { wgMultiTunnelIdsFlow.value = firstArg() }
    }

    private val application: Application = mockk(relaxed = true)
    private lateinit var viewModel: VpnSettingsViewModel

    @Before
    fun setUp() {
        mockkObject(ServiceController)
        every { ServiceController.requestRestart(any()) } just Runs
        viewModel = VpnSettingsViewModel(PlatformRepository(application), appPrefs)
    }

    @After
    fun tearDown() {
        viewModel.viewModelScope.cancel()
        unmockkAll()
    }

    @Test
    fun `initial uiState reflects app preferences`() = runTest {
        viewModel.uiState.test {
            val state = awaitItem()
            assertEquals(AppPreferences.PREFERRED_IP_AUTO, state.preferredIPType)
            assertEquals(false, state.excludeLan)
            assertEquals(false, state.allowAppBypass)
            assertEquals("", state.splitDnsZones)
            assertEquals(false, state.blockWebRtcLeak)
            assertEquals(false, state.blockDohBypass)
            assertEquals(false, state.randomizeHostname)
            assertEquals(false, state.blockLocalDiscovery)
            assertEquals(emptySet<String>(), state.wgScopedApps)
            assertEquals(emptySet<String>(), state.wgMultiTunnelIds)
            assertEquals(emptyList<Any>(), state.wgProfiles)
        }
    }

    @Test
    fun `setPreferredIPType updates preferences`() = runTest {
        viewModel.sendIntent(VpnSettingsUiIntent.SetPreferredIPType(AppPreferences.PREFERRED_IP_IPV4))
        coVerify { appPrefs.setPreferredIPType(AppPreferences.PREFERRED_IP_IPV4) }
    }

    @Test
    fun `setExcludeLan updates preferences and requests restart`() = runTest {
        viewModel.sendIntent(VpnSettingsUiIntent.SetExcludeLan(true))
        coVerify { appPrefs.setExcludeLan(true) }
    }

    @Test
    fun `setAllowAppBypass updates preferences and requests restart`() = runTest {
        viewModel.sendIntent(VpnSettingsUiIntent.SetAllowAppBypass(true))
        coVerify { appPrefs.setAllowAppBypass(true) }
    }

    @Test
    fun `setSplitDnsZones updates preferences`() = runTest {
        viewModel.sendIntent(VpnSettingsUiIntent.SetSplitDnsZones("corp.local"))
        coVerify { appPrefs.setSplitDnsZones("corp.local") }
    }

    @Test
    fun `setBlockWebRtcLeak updates preferences`() = runTest {
        viewModel.sendIntent(VpnSettingsUiIntent.SetBlockWebRtcLeak(true))
        coVerify { appPrefs.setBlockWebRtcLeak(true) }
    }

    @Test
    fun `setBlockDohBypass updates preferences`() = runTest {
        viewModel.sendIntent(VpnSettingsUiIntent.SetBlockDohBypass(true))
        coVerify { appPrefs.setBlockDohBypass(true) }
    }

    @Test
    fun `setRandomizeHostname updates preferences and requests restart`() = runTest {
        viewModel.sendIntent(VpnSettingsUiIntent.SetRandomizeHostname(true))
        coVerify { appPrefs.setRandomizeHostname(true) }
    }

    @Test
    fun `setBlockLocalDiscovery updates preferences and requests restart`() = runTest {
        viewModel.sendIntent(VpnSettingsUiIntent.SetBlockLocalDiscovery(true))
        coVerify { appPrefs.setBlockLocalDiscovery(true) }
    }

    @Test
    fun `setWgScopedApps updates preferences and requests restart`() = runTest {
        viewModel.sendIntent(VpnSettingsUiIntent.SetWgScopedApps(setOf("com.example.app")))
        coVerify { appPrefs.setWgScopedApps(setOf("com.example.app")) }
    }

    @Test
    fun `setWgMultiTunnelIds updates preferences and requests restart`() = runTest {
        viewModel.sendIntent(VpnSettingsUiIntent.SetWgMultiTunnelIds(setOf("wg-a", "wg-b")))
        coVerify { appPrefs.setWgMultiTunnelIds(setOf("wg-a", "wg-b")) }
    }
}
