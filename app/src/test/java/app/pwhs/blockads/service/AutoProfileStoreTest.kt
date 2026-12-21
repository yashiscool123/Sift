package app.pwhs.blockads.service

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

@RunWith(RobolectricTestRunner::class)
class AutoProfileStoreTest {

    @Test
    fun `serialize and parse keep the dns provider id`() {
        val rule = AutoProfileRule(
            ssid = "Home",
            routingMode = "direct",
            protectionLevel = "STRICT",
            dnsProviderId = "cloudflare"
        )
        val restored = AutoProfileStore.parse(AutoProfileStore.serialize(listOf(rule))).single()
        assertEquals(rule.id, restored.id)
        assertEquals("Home", restored.ssid)
        assertEquals("cloudflare", restored.dnsProviderId)
        assertEquals("direct", restored.routingMode)
        assertEquals("STRICT", restored.protectionLevel)
    }

    @Test
    fun `rules without a dns provider keep an empty selection`() {
        val json = """[{"id":"r1","ssid":"Work"}]"""
        val rule = AutoProfileStore.parse(json).single()
        assertEquals("", rule.dnsProviderId)
        assertTrue(rule.summary() == "Work")
    }

    @Test
    fun `summary shows the dns provider name`() {
        val rule = AutoProfileRule(ssid = "Home", dnsProviderId = "cloudflare")
        assertEquals("Home · Cloudflare DNS", rule.summary())
    }
}
