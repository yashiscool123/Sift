package app.pwhs.blockads.service

import android.content.Context
import androidx.test.core.app.ApplicationProvider
import app.pwhs.blockads.data.datastore.AppPreferences
import app.pwhs.blockads.data.datastore.DirectBootPreferences
import app.pwhs.blockads.data.datastore.prefs.newPreferencesDataStore
import app.pwhs.blockads.testutil.FakeRootShell
import app.pwhs.blockads.testutil.FakeRootShell.FakeResult
import app.pwhs.blockads.utils.LibsuRootShell
import kotlinx.coroutines.runBlocking
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.rules.TemporaryFolder
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

@RunWith(RobolectricTestRunner::class)
class DeviceHostnameManagerTest {

    @get:Rule
    val tempFolder = TemporaryFolder()

    private val context: Context = ApplicationProvider.getApplicationContext()
    private val prefs by lazy {
        AppPreferences(tempFolder.newPreferencesDataStore(), DirectBootPreferences(context))
    }
    private var netHostname = "original-net"
    private var deviceName = "Original Device"
    private var bootCount = 1
    private var failDeviceSet = false
    private val shell = FakeRootShell(respond = { handle(it) })

    @Before
    fun setUp() {
        IptablesManager.shell = shell
        DeviceHostnameManager.bootMarkerOverride = { "count:$bootCount" }
    }

    @After
    fun tearDown() {
        IptablesManager.shell = LibsuRootShell
        DeviceHostnameManager.bootMarkerOverride = null
    }

    @Test
    fun `apply reapplies after boot marker changes and keeps originals`() = runBlocking {
        prefs.setRandomizeHostname(true)
        DeviceHostnameManager.applyIfEnabled(context, prefs)

        val firstApplied = netHostname
        assertTrue(firstApplied.startsWith("sift-"))
        assertEquals(firstApplied, deviceName)
        assertEquals(Triple(true, "original-net", "Original Device"), prefs.getHostnameOriginalsSnapshot())
        assertEquals("count:1", prefs.getHostnameAppliedBootSnapshot())

        bootCount = 2
        netHostname = "original-net"
        deviceName = "Original Device"
        DeviceHostnameManager.applyIfEnabled(context, prefs)

        assertEquals(Triple(true, "original-net", "Original Device"), prefs.getHostnameOriginalsSnapshot())
        assertEquals("count:2", prefs.getHostnameAppliedBootSnapshot())
        assertTrue(netHostname.startsWith("sift-"))
        assertEquals(netHostname, deviceName)
        assertNotEquals(firstApplied, netHostname)
        assertEquals(2, shell.commands.count { it.startsWith("setprop net.hostname ") })
    }

    @Test
    fun `restore failure clears the applied marker and keeps originals for a later restore`() = runBlocking {
        prefs.setRandomizeHostname(true)
        DeviceHostnameManager.applyIfEnabled(context, prefs)
        val randomized = netHostname
        assertTrue(randomized.startsWith("sift-"))

        failDeviceSet = true
        DeviceHostnameManager.restore(context, prefs)

        assertEquals(Triple(false, "original-net", "Original Device"), prefs.getHostnameOriginalsSnapshot())
        assertEquals("", prefs.getHostnameAppliedBootSnapshot())
        assertTrue(prefs.hasHostnameOriginalsSnapshot())
        assertEquals("original-net", netHostname)
        assertEquals(randomized, deviceName)

        failDeviceSet = false
        DeviceHostnameManager.restore(context, prefs)

        assertEquals("original-net", netHostname)
        assertEquals("Original Device", deviceName)
        assertFalse(prefs.hasHostnameOriginalsSnapshot())
        assertEquals(Triple(false, "", ""), prefs.getHostnameOriginalsSnapshot())
    }

    @Test
    fun `restore without root clears the applied marker but keeps originals`() = runBlocking {
        prefs.setRandomizeHostname(true)
        DeviceHostnameManager.applyIfEnabled(context, prefs)
        val randomized = netHostname
        val unavailable = FakeRootShell(rootAfterBuilds = 5)
        IptablesManager.shell = unavailable

        DeviceHostnameManager.restore(context, prefs)

        assertTrue(unavailable.commands.isEmpty())
        assertEquals(Triple(false, "original-net", "Original Device"), prefs.getHostnameOriginalsSnapshot())
        assertEquals("", prefs.getHostnameAppliedBootSnapshot())
        assertTrue(prefs.hasHostnameOriginalsSnapshot())
        assertEquals(randomized, deviceName)

        IptablesManager.shell = shell
        DeviceHostnameManager.restore(context, prefs)

        assertEquals("original-net", netHostname)
        assertEquals("Original Device", deviceName)
        assertFalse(prefs.hasHostnameOriginalsSnapshot())
    }

    @Test
    fun `apply without root clears the applied marker and keeps originals`() = runBlocking {
        prefs.setRandomizeHostname(true)
        DeviceHostnameManager.applyIfEnabled(context, prefs)
        val randomized = netHostname
        val unavailable = FakeRootShell(rootAfterBuilds = 5)
        IptablesManager.shell = unavailable
        bootCount = 2

        DeviceHostnameManager.applyIfEnabled(context, prefs)

        assertTrue(unavailable.commands.isEmpty())
        assertEquals(Triple(false, "original-net", "Original Device"), prefs.getHostnameOriginalsSnapshot())
        assertEquals("", prefs.getHostnameAppliedBootSnapshot())
        assertTrue(prefs.hasHostnameOriginalsSnapshot())
        assertEquals(randomized, netHostname)
        assertEquals(randomized, deviceName)
    }

    private fun handle(cmd: String): FakeResult = when {
        cmd == "getprop net.hostname" -> FakeResult(out = listOf(netHostname))
        cmd == "settings get global device_name" ->
            FakeResult(out = listOf(deviceName.ifEmpty { "null" }))
        cmd.startsWith("setprop net.hostname ") -> {
            netHostname = unquote(cmd.removePrefix("setprop net.hostname "))
            FakeResult()
        }
        cmd.startsWith("settings put global device_name ") -> {
            if (failDeviceSet) {
                FakeResult(isSuccess = false, err = listOf("denied"))
            } else {
                deviceName = unquote(cmd.removePrefix("settings put global device_name "))
                FakeResult()
            }
        }
        cmd == "settings delete global device_name" -> {
            if (failDeviceSet) {
                FakeResult(isSuccess = false, err = listOf("denied"))
            } else {
                deviceName = ""
                FakeResult()
            }
        }
        else -> FakeResult()
    }

    private fun unquote(arg: String): String =
        arg.removeSurrounding("'").replace("'\\''", "'")
}
