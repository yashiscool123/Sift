package app.ys.sift.utils

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test
import java.net.InetAddress

class SystemDnsResolverTest {

    @Test
    fun `isPlaceholderOrInternalDns rejects 0_0_0_0, loopback, and vpn virtual dns`() {
        assertTrue(SystemDnsResolver.isPlaceholderOrInternalDns(null))
        assertTrue(SystemDnsResolver.isPlaceholderOrInternalDns(""))
        assertTrue(SystemDnsResolver.isPlaceholderOrInternalDns("0.0.0.0"))
        assertTrue(SystemDnsResolver.isPlaceholderOrInternalDns("::"))
        assertTrue(SystemDnsResolver.isPlaceholderOrInternalDns("127.0.0.1"))
        assertTrue(SystemDnsResolver.isPlaceholderOrInternalDns("100.64.100.1"))
        assertTrue(SystemDnsResolver.isPlaceholderOrInternalDns("fd00::1"))
        assertFalse(SystemDnsResolver.isPlaceholderOrInternalDns("1.1.1.1"))
        assertFalse(SystemDnsResolver.isPlaceholderOrInternalDns("192.168.1.1"))
    }

    @Test
    fun `resolvePair skips link-local IPv6 when IPv4 servers exist`() {
        val (primary, fallback) = SystemDnsResolver.resolvePair(
            listOf("fe80::1%wlan0", "0.0.0.0", "1.1.1.1", "1.0.0.1"),
            "9.9.9.9"
        )
        assertEquals("1.1.1.1", primary)
        assertEquals("1.0.0.1", fallback)
    }

    @Test
    fun `resolvePair falls back cleanly when active network reports only 0_0_0_0`() {
        val (primary, fallback) = SystemDnsResolver.resolvePair(
            listOf("0.0.0.0", "100.64.100.1"),
            "9.9.9.9"
        )
        assertEquals("8.8.8.8", primary)
        assertEquals("9.9.9.9", fallback)
    }

    @Test
    fun `extractAddresses filters unspecified and loopback addresses`() {
        val addrs = listOf(
            InetAddress.getByName("0.0.0.0"),
            InetAddress.getByName("127.0.0.1"),
            InetAddress.getByName("192.168.1.1"),
            InetAddress.getByName("8.8.8.8")
        )
        assertEquals(listOf("192.168.1.1", "8.8.8.8"), SystemDnsResolver.extractAddresses(addrs))
    }
}
