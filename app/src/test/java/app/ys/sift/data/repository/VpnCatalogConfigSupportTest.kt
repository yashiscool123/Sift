package app.ys.sift.data.repository

import app.ys.shared.data.entities.VpnServerEntry
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class VpnCatalogConfigSupportTest {

    @Test
    fun extractProxyConfigLink_readsRelativeAndAbsoluteDownloadLinks() {
        val relative = """
            <a class="pvl-connect" href="/protocols/download.php?protocol=vless&amp;id=abc123">Connect</a>
        """.trimIndent()
        assertEquals(
            "https://publicvpnlist.com/protocols/download.php?protocol=vless&id=abc123",
            VpnCatalogConfigSupport.extractProxyConfigLink(relative)
        )
        val absolute = """
            <a href="https://publicvpnlist.com/protocols/download.php?protocol=trojan&amp;id=ff">Download</a>
        """.trimIndent()
        assertEquals(
            "https://publicvpnlist.com/protocols/download.php?protocol=trojan&id=ff",
            VpnCatalogConfigSupport.extractProxyConfigLink(absolute)
        )
        assertNull(VpnCatalogConfigSupport.extractProxyConfigLink("<html></html>"))
    }

    @Test
    fun extractProxyUri_keepsValidUriAndStopsAtWhitespace() {
        val text = "vless://uuid@64.204.147.16:52014?security=reality&sni=cloudflare.com#DE 🇩🇪 | @Raydikalx\n"
        assertEquals(
            "vless://uuid@64.204.147.16:52014?security=reality&sni=cloudflare.com#DE",
            VpnCatalogConfigSupport.extractProxyUri(text)
        )
        assertEquals(
            "ss://YWVzLTI1Ni1nY206cGFzcw@82.47.142.9:19999#Croatia",
            VpnCatalogConfigSupport.extractProxyUri("ss://YWVzLTI1Ni1nY206cGFzcw@82.47.142.9:19999#Croatia")
        )
        assertNull(VpnCatalogConfigSupport.extractProxyUri("not a config"))
    }

    @Test
    fun buildProxyFreeOnlyOpenVpnConfig_rewritesRemoteAndProto() {
        val template = """
            client
            dev tun
            proto udp
            remote 219.100.37.7 1194
            cipher AES-128-CBC
            <ca>
            CERT
            </ca>
        """.trimIndent()
        val built = VpnCatalogConfigSupport.buildProxyFreeOnlyOpenVpnConfig(
            template,
            "vpn839780674.opengw.net"
        )
        assertTrue(built.contains("remote vpn839780674.opengw.net 443"))
        assertTrue(built.contains("proto tcp"))
        assertTrue(!built.contains("remote 219.100.37.7 1194"))
        assertTrue(!built.contains("proto udp"))
        assertTrue(built.contains("<ca>"))
        assertTrue(built.endsWith("\n"))
    }

    @Test
    fun decodeVpnGateConfig_decodesBase64Field() {
        val config = "client\nremote 203.0.113.5 443\nproto tcp\n"
        val encoded = java.util.Base64.getEncoder().encodeToString(config.toByteArray(Charsets.UTF_8))
        val line = "host,203.0.113.5,1,2,3,Japan,JP,4,5,6,7,2weeks,Operator,Hi,$encoded"
        assertEquals(config, VpnCatalogConfigSupport.decodeVpnGateConfig(line))
        assertNull(VpnCatalogConfigSupport.decodeVpnGateConfig("#header,$encoded"))
    }

    @Test
    fun numericId_readsFromEntryIdOrDetailUrl() {
        val fromId = VpnServerEntry(
            id = "publicvpnlist:3733528",
            name = "Japan #3733528",
            provider = "IPSpeed",
            host = "118.154.231.254",
            port = 1893,
            protocol = "openvpn",
            source = PublicVpnListParser.SOURCE
        )
        assertEquals("3733528", VpnCatalogConfigSupport.numericId(fromId))

        val fromUrl = fromId.copy(
            id = "custom:abc",
            auditUrl = "https://publicvpnlist.com/server/915221/"
        )
        assertEquals("915221", VpnCatalogConfigSupport.numericId(fromUrl))
    }
}
