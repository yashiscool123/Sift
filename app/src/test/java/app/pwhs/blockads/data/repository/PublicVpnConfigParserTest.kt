package app.pwhs.blockads.data.repository

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class PublicVpnConfigParserTest {

    private val openVpnText = "client\nremote 203.0.113.9 1194 udp\nproto udp\n<ca>\nCERT\n</ca>\n"
    private val wireGuardText = "[Interface]\nPrivateKey = aGVsbG8=\nAddress = 10.0.0.2/32\n\n[Peer]\nPublicKey = d29ybGQ=\nAllowedIPs = 0.0.0.0/0\nEndpoint = 198.51.100.20:51820\n"

    @Test
    fun parseGitHubContents_readsNameAndDownloadUrl() {
        val json = "[{\"name\":\"server_0_JP.ovpn\",\"download_url\":\"https://example.test/a.ovpn\"}," +
            "{\"name\":\"README.md\",\"download_url\":null}]"
        val files = PublicVpnConfigParser.parseGitHubContents(json)
        assertEquals(1, files.size)
        assertEquals("server_0_JP.ovpn", files[0].name)
    }

    @Test
    fun parseOpenVpn_buildsPublicEntry() {
        val entry = PublicVpnConfigParser.parseOpenVpn(openVpnText, "server_0_JP.ovpn", PublicVpnConfigImporter.AUTO_OVPN_SOURCE)
        assertNotNull(entry)
        assertEquals("203.0.113.9", entry!!.host)
        assertEquals(1194, entry.port)
        assertEquals("JP", entry.countryCode)
        assertEquals("openvpn", entry.protocol)
        assertEquals("public:9xN/auto-ovpn", entry.source)
        assertTrue(entry.id.startsWith("public-ovpn-"))
        assertEquals(openVpnText, entry.openVpnConfig)
    }

    @Test
    fun parseWireGuard_buildsPublicEntry() {
        val entry = PublicVpnConfigParser.parseWireGuard(wireGuardText, "AAAAAAAAAAAAAA.conf", PublicVpnConfigImporter.WIREGUARD_CONF_SOURCE)
        assertNotNull(entry)
        assertEquals("198.51.100.20", entry!!.host)
        assertEquals(51820, entry.port)
        assertEquals("wireguard", entry.protocol)
        assertEquals("public:colourlessking/wireguard-configs", entry.source)
        assertEquals(wireGuardText, entry.wireGuardConfig)
    }

    @Test
    fun parsers_rejectInvalidInput() {
        assertNull(PublicVpnConfigParser.parseOpenVpn("client\nproto udp\n", "bad.ovpn", "src"))
        assertNull(PublicVpnConfigParser.parseOpenVpn("remote 203.0.113.9 99999\n", "bad.ovpn", "src"))
        assertNull(PublicVpnConfigParser.parseWireGuard("[Interface]\nAddress = 10.0.0.2/32\n", "bad.conf", "src"))
    }
}
