package app.pwhs.blockads.ui.trustednetworks

import android.app.Application
import androidx.lifecycle.viewModelScope
import app.pwhs.blockads.data.datastore.AppPreferences
import app.pwhs.blockads.data.repository.PlatformRepository
import app.pwhs.blockads.service.AutoProfileRule
import app.pwhs.blockads.service.AutoProfileStore
import app.pwhs.blockads.service.TrustedNetworkManager
import io.mockk.coEvery
import io.mockk.every
import io.mockk.mockk
import io.mockk.mockkObject
import io.mockk.unmockkAll
import kotlinx.coroutines.Job
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.joinAll
import kotlinx.coroutines.runBlocking
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

@RunWith(RobolectricTestRunner::class)
class TrustedNetworksViewModelTest {

    private val ssids = MutableStateFlow(emptySet<String>())
    private val pause = MutableStateFlow(false)
    private val useSystemDns = MutableStateFlow(false)
    private val autoEnabled = MutableStateFlow(false)
    private val autoRules = MutableStateFlow("[]")

    private val appPrefs: AppPreferences = mockk(relaxed = true) {
        every { trustedSsids } returns ssids
        every { pauseOnTrustedEnabled } returns pause
        every { useSystemDnsOnTrustedEnabled } returns useSystemDns
        every { autoProfilesEnabled } returns autoEnabled
        every { autoProfileRules } returns autoRules
        coEvery { getTrustedSsidsSnapshot() } answers { ssids.value }
        coEvery { setTrustedSsids(any()) } coAnswers { ssids.value = firstArg() }
        coEvery { setPauseOnTrustedEnabled(any()) } coAnswers { pause.value = firstArg() }
        coEvery { setUseSystemDnsOnTrustedEnabled(any()) } coAnswers { useSystemDns.value = firstArg() }
        coEvery { setAutoProfilesEnabled(any()) } coAnswers { autoEnabled.value = firstArg() }
        coEvery { getAutoProfileRulesSnapshot() } answers { autoRules.value }
        coEvery { setAutoProfileRules(any()) } coAnswers { autoRules.value = firstArg() }
    }

    @Before
    fun setUp() {
        mockkObject(TrustedNetworkManager.Companion)
        every { TrustedNetworkManager.currentSsid(any()) } returns "Home"
    }

    @After
    fun tearDown() {
        unmockkAll()
    }

    private fun TrustedNetworksViewModel.runAndSettle(action: TrustedNetworksViewModel.() -> Unit) {
        val job = viewModelScope.coroutineContext[Job]!!
        val before = job.children.toSet()
        action()
        runBlocking { (job.children.toSet() - before).joinAll() }
    }

    private fun viewModel() = TrustedNetworksViewModel(
        appPrefs,
        PlatformRepository(mockk<Application>(relaxed = true))
    )

    @Test
    fun `adding the current network trusts a new SSID`() {
        val vm = viewModel()

        vm.runAndSettle { addCurrentNetwork() }

        assertEquals(setOf("Home"), ssids.value)
    }

    @Test
    fun `enabling useSystemDns turns off pauseOnTrusted and vice versa`() {
        val vm = viewModel()

        vm.runAndSettle { setPauseOnTrustedEnabled(true) }
        assertTrue(pause.value)
        assertFalse(useSystemDns.value)

        vm.runAndSettle { setUseSystemDnsOnTrustedEnabled(true) }
        assertFalse(pause.value)
        assertTrue(useSystemDns.value)
    }

    @Test
    fun `auto profile rules add and remove persist`() {
        val vm = viewModel()

        vm.runAndSettle { addAutoProfile(AutoProfileRule(id = "one", ssid = "Home")) }
        vm.runAndSettle { addAutoProfile(AutoProfileRule(id = "two", ssid = "Office")) }
        assertEquals(listOf("one", "two"), AutoProfileStore.parse(autoRules.value).map { it.id })

        vm.runAndSettle { removeAutoProfile("one") }
        assertEquals(listOf("two"), AutoProfileStore.parse(autoRules.value).map { it.id })
    }
}
