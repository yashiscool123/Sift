package app.pwhs.blockads.data.datastore.prefs

import androidx.datastore.core.DataStore
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.emptyPreferences
import app.pwhs.blockads.data.entities.WireGuardConfig
import app.pwhs.blockads.data.entities.WireGuardInterface
import app.pwhs.blockads.data.entities.WireGuardPeer
import app.pwhs.blockads.data.entities.WireGuardProfile
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class WireGuardPreferencesTest {

    private class InMemoryDataStore : DataStore<Preferences> {
        private val state = MutableStateFlow(emptyPreferences())
        override val data: Flow<Preferences> = state

        override suspend fun updateData(transform: suspend (t: Preferences) -> Preferences): Preferences {
            val updated = transform(state.value)
            state.value = updated
            return updated
        }
    }

    private fun newPreferences(): WireGuardPreferences = WireGuardPreferences(InMemoryDataStore())

    @Test
    fun `allowAppBypass stays opt-in so WireGuard mode starts non-bypassable`() = runTest {
        assertFalse(newPreferences().allowAppBypass.first())
    }

    @Test
    fun `allowAppBypass keeps an explicit opt-in`() = runTest {
        val prefs = newPreferences()
        prefs.setAllowAppBypass(true)
        assertTrue(prefs.allowAppBypass.first())
    }

    @Test
    fun `excludeLan defaults to true`() = runTest {
        assertTrue(newPreferences().excludeLan.first())
    }

    private fun profile(id: String, vararg allowed: String) = WireGuardProfile(
        id = id,
        name = id,
        config = WireGuardConfig(
            WireGuardInterface(privateKey = "k", address = listOf("10.0.0.2/32")),
            listOf(WireGuardPeer(publicKey = "p", allowedIPs = allowed.toList())),
        ),
    )

    @Test
    fun `deleting the active profile falls back past broken profiles`() = runTest {
        val prefs = newPreferences()
        prefs.addOrUpdateWgProfile(profile("good", "10.0.0.0/24"), makeActive = true)
        prefs.addOrUpdateWgProfile(profile("broken"))
        prefs.addOrUpdateWgProfile(profile("other", "0.0.0.0/0"))
        prefs.removeWgProfile("good")
        assertEquals("other", prefs.getActiveWgProfileSnapshot()?.id)
    }

    @Test
    fun `no active profile when only broken ones remain`() = runTest {
        val prefs = newPreferences()
        prefs.addOrUpdateWgProfile(profile("good", "10.0.0.0/24"), makeActive = true)
        prefs.addOrUpdateWgProfile(profile("broken", "fe80::1%wlan0/64"))
        prefs.removeWgProfile("good")
        assertNull(prefs.getActiveWgProfileSnapshot())
    }

    @Test
    fun `scoped apps and multi tunnel ids default empty and round trip`() = runTest {
        val prefs = newPreferences()
        assertTrue(prefs.getWgScopedAppsSnapshot().isEmpty())
        assertTrue(prefs.getWgMultiTunnelIdsSnapshot().isEmpty())

        prefs.setWgScopedApps(setOf("com.example.app"))
        prefs.setWgMultiTunnelIds(setOf("a", "b"))
        assertEquals(setOf("com.example.app"), prefs.getWgScopedAppsSnapshot())
        assertEquals(setOf("a", "b"), prefs.getWgMultiTunnelIdsSnapshot())
    }

    @Test
    fun `selected profiles use the active profile until two valid ones are chosen`() = runTest {
        val prefs = newPreferences()
        prefs.addOrUpdateWgProfile(profile("a", "0.0.0.0/0"), makeActive = true)
        prefs.addOrUpdateWgProfile(profile("b", "0.0.0.0/0"))

        assertEquals(listOf("a"), prefs.getWgSelectedProfilesSnapshot().map { it.id })

        prefs.setWgMultiTunnelIds(setOf("a", "b"))
        assertEquals(listOf("a", "b"), prefs.getWgSelectedProfilesSnapshot().map { it.id })
    }

    @Test
    fun `invalid selected profiles fall back to the active profile`() = runTest {
        val prefs = newPreferences()
        prefs.addOrUpdateWgProfile(profile("good", "0.0.0.0/0"), makeActive = true)
        prefs.addOrUpdateWgProfile(profile("broken"))
        prefs.addOrUpdateWgProfile(profile("other", "0.0.0.0/0"))

        prefs.setWgMultiTunnelIds(setOf("good", "broken"))
        assertEquals(listOf("good"), prefs.getWgSelectedProfilesSnapshot().map { it.id })

        prefs.setWgMultiTunnelIds(setOf("good", "other"))
        assertEquals(listOf("good", "other"), prefs.getWgSelectedProfilesSnapshot().map { it.id })
    }

    @Test
    fun `removing a profile drops it from multi tunnel selection`() = runTest {
        val prefs = newPreferences()
        prefs.addOrUpdateWgProfile(profile("a", "0.0.0.0/0"), makeActive = true)
        prefs.addOrUpdateWgProfile(profile("b", "0.0.0.0/0"))
        prefs.addOrUpdateWgProfile(profile("c", "0.0.0.0/0"))
        prefs.setWgMultiTunnelIds(setOf("a", "b", "c"))

        prefs.removeWgProfile("b")
        assertEquals(setOf("a", "c"), prefs.getWgMultiTunnelIdsSnapshot())
    }
}
