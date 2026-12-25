package app.ys.sift.data.repository

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class NewVpnSourcesParserTest {

    @Test
    fun allServersParser_parsesProtocolsDetailsAndPagination() {
        val html = """
            <html><body>
            <span>Page 1 of 3</span>
            <table>
            <tr><th>Endpoint</th><th>Connection</th></tr>
            <tr>
              <td data-label="Endpoint"><span class="pvl-protocol-label">VLESS</span><a href="/vless/server/pvlp_c1569e8c73b356019ae6389f/"><code>64.204.147.16:52014</code></a><span class="vless-status-badge">Tunnel OK</span></td>
              <td data-label="Connection"><div><strong>TCP</strong><span>REALITY</span></div></td>
              <td data-label="Exit IP"><code class="vless-exit-ip">64.204.212.16</code><span class="vless-exit-country">Germany</span></td>
              <td data-label="Performance"><div><span><small>Speed</small><strong>7 Mbps</strong></span><span><small>Handshake</small><strong>288 ms</strong></span><span><small>HTTPS</small><strong>491 ms</strong></span></div></td>
              <td data-label="Checked"><time datetime="2026-12-20T21:48:25Z">2026-12-20</time><span class="pvl-stability" data-checks="2" data-success="50"><strong>50% successful</strong></span></td>
              <td data-label="Source"><span>0xRadikal verified downloadable configs</span></td>
            </tr>
            <tr>
              <td data-label="Endpoint"><span class="pvl-protocol-label">SHADOWSOCKS</span><a href="/shadowsocks/server/pvlp_abc/"><code>82.47.142.9:19999</code></a><span class="vless-status-badge">Tunnel OK</span></td>
              <td data-label="Connection"><div><strong>TCP</strong><span>NONE</span></div></td>
              <td data-label="Exit IP"><span class="vless-exit-country">Croatia</span></td>
              <td data-label="Performance"><div><span><small>Speed</small><strong>3 Mbps</strong></span><span><small>Tunnel RTT</small><strong>240 ms</strong></span></div></td>
              <td data-label="Checked"><time datetime="2026-12-17T06:42:33Z">2026-12-17</time><span class="pvl-stability" data-checks="0" data-success=""><strong>unavailable</strong></span></td>
              <td data-label="Source"><span>Matin Shadowsocks</span></td>
            </tr>
            </table>
            </body></html>
        """.trimIndent()
        assertEquals(3, PublicVpnListAllServersParser.extractTotalPages(html))
        val entries = PublicVpnListAllServersParser.parse(html, nowMs = 1_700_000_000_000L)
        assertEquals(2, entries.size)

        val first = entries[0]
        assertEquals("publicvpnlist:pvlp_c1569e8c73b356019ae6389f", first.id)
        assertEquals("Germany #pvlp_c1569e8c73b356019ae6389f", first.name)
        assertEquals("0xRadikal verified downloadable configs", first.provider)
        assertEquals("PublicVPNList (VLESS)", first.application)
        assertEquals("Germany", first.country)
        assertEquals("DE", first.countryCode)
        assertEquals("64.204.147.16", first.host)
        assertEquals(52014, first.port)
        assertEquals("vless", first.protocol)
        assertTrue(first.notes.contains("TCP/REALITY"))
        assertEquals(491L, first.latencyMs)
        assertEquals(50, first.availabilityPercent)
        assertEquals(true, first.isOnline)
        assertEquals(PublicVpnListAllServersParser.SOURCE, first.source)
        assertEquals("https://publicvpnlist.com/vless/server/pvlp_c1569e8c73b356019ae6389f/", first.auditUrl)
        assertTrue(first.notes.contains("50% success (2 checks)"))
        assertTrue(first.notes.contains("7 Mbps"))

        val second = entries[1]
        assertEquals("Croatia", second.country)
        assertEquals("HR", second.countryCode)
        assertEquals("shadowsocks", second.protocol)
        assertEquals(240L, second.latencyMs)
        assertNull(second.availabilityPercent)
        assertTrue(second.notes.contains("Tunnel OK"))
        assertEquals("Matin Shadowsocks", second.notes.substringAfterLast(" · "))
    }

    @Test
    fun proxyFreeOnlyParser_readsNextDataVpnList() {
        val html = """
            <html><body>
            <script id="__NEXT_DATA__" type="application/json">{"props":{"pageProps":{"totalPages":15,"vpnList":[{"ip":"90.189.153.227","host":"vpn255126195.opengw.net","latency":"9 ms","username":"vpn","password":"vpn","speed":"6 ms","upTime":95,"updatedAt":"8 min","country":{"name":"Russia","code":"russia","countryCode":"RU"}}]}}}</script>
            </body></html>
        """.trimIndent()
        val page = ProxyFreeOnlyParser.parsePage(html, nowMs = 1_700_000_000_000L)
        assertEquals(15, page.totalPages)
        val entry = page.entries.single()
        assertEquals("proxyfreeonly:vpn255126195.opengw.net", entry.id)
        assertEquals("Russia #90.189.153.227", entry.name)
        assertEquals("ProxyFreeOnly (VPN Gate)", entry.application)
        assertEquals("RU", entry.countryCode)
        assertEquals("vpn255126195.opengw.net", entry.host)
        assertEquals(1194, entry.port)
        assertEquals("openvpn", entry.protocol)
        assertEquals(9L, entry.latencyMs)
        assertEquals(95, entry.availabilityPercent)
        assertTrue(entry.requiresAuth)
        assertEquals(true, entry.isOnline)
        assertEquals(ProxyFreeOnlyParser.SOURCE, entry.source)
        assertTrue(entry.notes.contains("Login vpn / vpn"))
        assertTrue(entry.notes.contains("Uptime 95%"))
        assertEquals(1_700_000_000_000L, entry.lastCheckedMs)
    }

    @Test
    fun x4BNetParser_keepsOnlyValidIpv4Cidrs() {
        val ranges = X4BNetParser.parse(
            """
            # comment
            1.12.0.0/14
            1.44.96.0/24
            bad line
            300.1.1.1/24
            10.0.0.0/33
            203.0.113.5
            1.12.0.0/14
            198.51.100.0/24 # inline comment
            """.trimIndent()
        )
        assertEquals(listOf("1.12.0.0/14", "1.44.96.0/24", "198.51.100.0/24"), ranges)
        assertTrue(X4BNetParser.isValid("10.0.0.0/8"))
        assertFalse(X4BNetParser.isValid("10.0.0.0/33"))
        assertFalse(X4BNetParser.isValid("nope"))
    }
}
