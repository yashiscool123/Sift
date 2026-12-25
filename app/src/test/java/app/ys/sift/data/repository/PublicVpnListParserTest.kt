package app.ys.sift.data.repository

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class PublicVpnListParserTest {

    @Test
    fun extractDataUrl_readsScriptEndpointAndResolvesAbsoluteUrl() {
        val html = """
            <html><body>
            <script id="vpn-data" type="application/json" data-src="/local/api/vpn-data.php?v=123"></script>
            </body></html>
        """.trimIndent()
        assertEquals(
            "https://publicvpnlist.com/local/api/vpn-data.php?v=123",
            PublicVpnListParser.extractDataUrl(html)
        )
        assertEquals(
            PublicVpnListParser.FALLBACK_DATA_URL,
            PublicVpnListParser.resolveDataUrl("<html></html>")
        )
    }

    @Test
    fun parse_mapsAllAvailableDetailsAndSkipsInvalidRows() {
        val body = """
            [
              {
                "id": 69064,
                "country": "japan",
                "countryName": "Japan",
                "host": "211.14.226.154",
                "ip": "211.14.226.154",
                "port": 1676,
                "proto": "tcp",
                "source": "IPSpeed",
                "speed": 0.73,
                "latency": 267,
                "checkerMeasuredThroughputMbps": 0.5,
                "checkerMeasuredTunnelRttMs": 300,
                "successRate": 0.9333,
                "freshness": "Fresh",
                "verificationLabel": "Working by successful check",
                "isWorking": true,
                "isVerified": true,
                "checkedAt": "2026-12-24T19:24:15Z",
                "detailUrl": "/server/69064/"
              },
              {
                "id": 2,
                "country": "vietnam",
                "countryName": "Vietnam",
                "host": "115.75.13.5",
                "ip": "115.75.13.5",
                "port": 1296,
                "proto": "udp",
                "source": "AutoOVPN",
                "speed": null,
                "latency": null,
                "checkerMeasuredThroughputMbps": 1.66,
                "successRate": 0.4,
                "verificationLabel": "Active - not yet verified",
                "isWorking": false,
                "isVerified": false
              },
              {"id": 3, "host": "", "ip": "", "port": 443},
              {"id": 4, "host": "203.0.113.9", "port": 0}
            ]
        """.trimIndent()
        val entries = PublicVpnListParser.parse(body, nowMs = 1_700_000_000_000L)

        assertEquals(2, entries.size)
        val first = entries[0]
        assertEquals("publicvpnlist:69064", first.id)
        assertEquals("Japan #69064", first.name)
        assertEquals("IPSpeed", first.provider)
        assertEquals("PublicVPNList (OpenVPN)", first.application)
        assertEquals("Japan", first.country)
        assertEquals("JP", first.countryCode)
        assertEquals("211.14.226.154", first.host)
        assertEquals(1676, first.port)
        assertEquals("openvpn", first.protocol)
        assertEquals(267L, first.latencyMs)
        assertEquals(93, first.availabilityPercent)
        assertEquals(true, first.isOnline)
        assertEquals(PublicVpnListParser.SOURCE, first.source)
        assertEquals("https://publicvpnlist.com/server/69064/", first.auditUrl)
        assertTrue(first.notes.contains("TCP"))
        assertTrue(first.notes.contains("0.73 Mbps"))
        assertTrue(first.notes.contains("Working by successful check"))
        assertTrue(first.lastCheckedMs > 0)

        val second = entries[1]
        assertEquals("VN", second.countryCode)
        assertNull(second.latencyMs)
        assertEquals(40, second.availabilityPercent)
        assertNull(second.isOnline)
        assertTrue(second.notes.contains("UDP"))
        assertTrue(second.notes.contains("1.66 Mbps"))
        assertEquals("Active - not yet verified", second.notes.substringAfterLast(" · "))
        assertEquals(1_700_000_000_000L, second.lastCheckedMs)
    }
}
