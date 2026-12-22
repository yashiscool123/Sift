package app.ys.sift.service.vpn

import android.net.IpPrefix
import android.net.VpnService
import android.os.Build
import android.os.ParcelFileDescriptor
import app.ys.sift.R
import app.ys.sift.data.datastore.AppPreferences
import app.ys.sift.data.entities.WireGuardConfig
import app.ys.sift.data.entities.WireGuardProfile
import app.ys.sift.data.entities.WireGuardTunnelEntry
import app.ys.sift.utils.NetworkInfoHelper
import app.ys.sift.utils.SubnetDecomposer
import app.ys.sift.utils.WgConfigIssue
import app.ys.sift.utils.wgRoutingFromPeers
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.runBlocking
import timber.log.Timber
import java.net.Inet4Address
import java.net.Inet6Address
import java.net.InetAddress

sealed interface TunnelResult {
    data class Success(
        val vpnInterface: ParcelFileDescriptor,
        val resolvedWgConfigJson: String
    ) : TunnelResult

    data object PermissionRevoked : TunnelResult
    data class InvalidWireGuardConfig(val issue: WgConfigIssue) : TunnelResult
    data object Failure : TunnelResult
}

class VpnTunnelBuilder(
    private val vpnService: VpnService,
    private val appPrefs: AppPreferences,
    private val hasLanIsolationRules: () -> Boolean = { false },
    private val hasIpv6Provider: () -> Boolean = { NetworkInfoHelper.hasRoutableIpv6(vpnService) }
) {

    fun establish(whitelistedApps: Set<String>): TunnelResult {
        if (VpnService.prepare(vpnService) != null) {
            Timber.e("VPN is not prepared or permission was revoked.")
            return TunnelResult.PermissionRevoked
        }

        return try {
            val routingMode = runBlocking {
                appPrefs.getRoutingModeSnapshot()
            }
            var resolvedWgConfigJson = ""
            val isWg = when (routingMode) {
                AppPreferences.ROUTING_MODE_WIREGUARD -> true
                AppPreferences.ROUTING_MODE_PROXY_VPN -> runBlocking { appPrefs.getActiveProxyTypeSnapshot() } == AppPreferences.PROXY_TYPE_WIREGUARD
                else -> false
            }

            val isSs = when (routingMode) {
                AppPreferences.ROUTING_MODE_SHADOWSOCKS -> true
                AppPreferences.ROUTING_MODE_PROXY_VPN -> runBlocking {
                    try {
                        appPrefs.getActiveProxyTypeSnapshot()
                    } catch (_: Exception) {
                        ""
                    }
                } == AppPreferences.PROXY_TYPE_SHADOWSOCKS
                else -> false
            }

            val isProxyOutbound = when (routingMode) {
                AppPreferences.ROUTING_MODE_SHADOWSOCKS -> true
                AppPreferences.ROUTING_MODE_PROXY_VPN -> {
                    val type = runBlocking {
                        try {
                            appPrefs.getActiveProxyTypeSnapshot()
                        } catch (_: Exception) {
                            ""
                        }
                    }
                    type.isNotEmpty() && type != AppPreferences.PROXY_TYPE_WIREGUARD
                }
                else -> false
            }

            val wgProfiles: List<WireGuardProfile> =
                if (isWg) {
                    runBlocking {
                        try {
                            appPrefs.getWgSelectedProfilesSnapshot()
                        } catch (_: Exception) {
                            emptyList()
                        }
                    }.mapNotNull { profile ->
                        try {
                            profile.copy(config = resolveWireGuardEndpoints(profile.config))
                        } catch (e: Exception) {
                            Timber.e(e, "Failed to parse WireGuard config, falling back to direct")
                            null
                        }
                    }
                } else emptyList()

            val lanIsolation = hasLanIsolationRules()
            val builder = if (wgProfiles.isNotEmpty()) {
                val tunnelCount = wgProfiles.size
                Timber.d("Establishing VPN in WireGuard mode (tunnels=$tunnelCount, lanIsolation=$lanIsolation)")
                val appName = vpnService.getString(R.string.app_name)
                val b = vpnService.Builder()
                    .setSession(if (tunnelCount > 1) "$appName WireGuard ($tunnelCount)" else "$appName WireGuard")
                    // Fail closed: a non-blocking tunnel lets apps reach the network
                    // unfiltered until this interface is up.
                    .setBlocking(true)
                    .setMtu(1280)

                val seenAddresses = mutableSetOf<String>()
                for (profile in wgProfiles) {
                    for (addr in profile.config.interfaceConfig.address) {
                        if (!seenAddresses.add(addr)) continue
                        val parts = addr.split("/")
                        val ip = parts[0]
                        val prefix = parts.getOrNull(1)?.toIntOrNull()
                        if (ip.contains(":")) {
                            b.addAddress(ip, prefix ?: 128)
                        } else {
                            b.addAddress(ip, prefix ?: 32)
                        }
                    }
                }

                val resolvedEntries = mutableListOf<Pair<WireGuardProfile, WireGuardConfig>>()
                val seenRoutes = mutableSetOf<String>()
                var anyFullTunnel = false
                var addedV4Bypass = false
                var addedV6Bypass = false
                val excludeLan = runBlocking { appPrefs.excludeLan.first() } && !lanIsolation
                for (profile in wgProfiles) {
                    // Fail closed: connecting with routes missing would send traffic the user expects tunneled out directly.
                    val routing = wgRoutingFromPeers(profile.config.peers)
                    routing.issue?.let {
                        Timber.e("WireGuard: refusing to connect, $it")
                        return TunnelResult.InvalidWireGuardConfig(it)
                    }
                    // wireguard-go must get the same normalized entries the TUN routes; one bad entry fails the whole device.
                    resolvedEntries += profile to profile.config.copy(peers = routing.peers)
                    anyFullTunnel = anyFullTunnel || routing.isFullTunnel
                    for (route in routing.tunRoutes) {
                        // The decomposed routes stand in for 0.0.0.0/0 and also work below API 33.
                        if (excludeLan && !route.isIpv6 && route.prefixLength == 0) {
                            if (!addedV4Bypass) {
                                addIpv4Routes(b, excludeLan = true)
                                addedV4Bypass = true
                            }
                        } else if (excludeLan && route.isIpv6 && route.prefixLength == 0) {
                            if (!addedV6Bypass) {
                                addIpv6Routes(b, excludeLan = true)
                                addedV6Bypass = true
                            }
                        } else if (seenRoutes.add("${route.address}/${route.prefixLength}")) {
                            b.addRoute(route.address, route.prefixLength)
                        }
                    }
                }
                // Every packet must enter the local filter tunnel, even with a split-tunnel WireGuard profile,
                // except where excludeLan decomposed IPv4/IPv6 routes to keep LAN direct below API 33.
                if (!addedV4Bypass && seenRoutes.add("0.0.0.0/0")) b.addRoute("0.0.0.0", 0)
                if (!addedV6Bypass && seenRoutes.add("::/0")) b.addRoute("::", 0)
                anyFullTunnel = true
                resolvedWgConfigJson = if (resolvedEntries.size == 1) {
                    resolvedEntries[0].second.toJson()
                } else {
                    WireGuardTunnelEntry.listToJson(
                        resolvedEntries.map { (profile, config) ->
                            WireGuardTunnelEntry(profile.id, profile.name, config)
                        }
                    )
                }
                Timber.d("WireGuard tunnels=$tunnelCount routes=${seenRoutes.size} fullTunnel=$anyFullTunnel")

                // Full tunnel only: excludeRoute overrides a matching addRoute, so in split mode it would untunnel a listed LAN range.
                if (anyFullTunnel && excludeLan && Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                    try {
                        val wgAddrs = wgProfiles.flatMap { profile ->
                            profile.config.interfaceConfig.address.map { it.split("/")[0] }
                        }
                        if (wgAddrs.none { it.startsWith("10.") }) {
                            b.excludeRoute(IpPrefix(InetAddress.getByName("10.0.0.0"), 8))
                        }
                        if (wgAddrs.none { addr -> (16..31).any { addr.startsWith("172.$it.") } }) {
                            b.excludeRoute(IpPrefix(InetAddress.getByName("172.16.0.0"), 12))
                        }
                        if (wgAddrs.none { it.startsWith("192.168.") }) {
                            b.excludeRoute(IpPrefix(InetAddress.getByName("192.168.0.0"), 16))
                        }
                        b.excludeRoute(IpPrefix(InetAddress.getByName("169.254.0.0"), 16))
                        // Do NOT exclude fc00::/7 because fd00::1 (our synthetic DNS) is within fc00::/7
                        b.excludeRoute(IpPrefix(InetAddress.getByName("fe80::"), 10))
                        Timber.d("LAN excluded from WireGuard VPN routes")
                    } catch (e: Exception) {
                        Timber.w(e, "Failed to exclude LAN routes")
                    }
                }

                b.addAddress("100.64.100.2", 32)
                b.addDnsServer("100.64.100.1")
                b.addRoute("100.64.100.1", 32)
                b.addAddress("fd00::2", 128)
                b.addDnsServer("fd00::1")
                b.addRoute("fd00::1", 128)
                b
            } else {
                val tailscaleEnabled = runBlocking {
                    runCatching { appPrefs.tailscale.isEnabledSnapshot() }.getOrDefault(false)
                }
                val excludeLanPref = runBlocking { appPrefs.excludeLan.first() }
                // When Tailscale is enabled, RFC1918 LAN packets must enter the Go tunnel so
                // Subnet Router CIDRs can be matched; non-Tailscale LAN IPs are dialed directly
                // via protected sockets inside Go's FullTunnel handler.
                val excludeLan = excludeLanPref && !tailscaleEnabled && !lanIsolation
                val preferredIp = runBlocking { appPrefs.preferredIPType.first() }
                // The preference only decides which records the engine hands out; it must
                // not take a family out of the tunnel. Leaving IPv6 unrouted sends it past
                // the filter, so carry it whenever the device can actually use IPv6.
                val allowIpv6 = preferredIp == AppPreferences.PREFERRED_IP_IPV6 || hasIpv6Provider()
                // IPv4 always stays in the tunnel; the preferred IP type only controls DNS answers.
                val allowIpv4 = true
                Timber.d("Establishing VPN in direct mode (fullTunnel=true, excludeLan=$excludeLan, excludeLanPref=$excludeLanPref, tailscale=$tailscaleEnabled, preferredIp=$preferredIp, allowIpv6=$allowIpv6)")
                val appName = vpnService.getString(R.string.app_name)
                val b = vpnService.Builder()
                    .setSession(if (isSs) "$appName Outline" else appName)
                    .addAddress("100.64.100.2", 32)
                    .addRoute("100.64.100.1", 32)
                    .addDnsServer("100.64.100.1")
                    // Fail closed: no packet leaves the device unfiltered while the
                    // engine is still starting or after it exits.
                    .setBlocking(true)
                    .setMtu(1350)
                if (allowIpv6) {
                    b.addAddress("fd00::2", 128)
                    b.addRoute("fd00::1", 128)
                    b.addDnsServer("fd00::1")
                }
                if (allowIpv4) {
                    addIpv4Routes(b, excludeLan)
                }
                if (allowIpv6) {
                    addIpv6Routes(b, excludeLan)
                }
                if (excludeLan && Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                    try {
                        if (allowIpv4) {
                            b.excludeRoute(IpPrefix(InetAddress.getByName("10.0.0.0"), 8))
                            b.excludeRoute(IpPrefix(InetAddress.getByName("172.16.0.0"), 12))
                            b.excludeRoute(IpPrefix(InetAddress.getByName("192.168.0.0"), 16))
                            b.excludeRoute(IpPrefix(InetAddress.getByName("169.254.0.0"), 16))
                        }
                        if (allowIpv6) {
                            // Do NOT exclude fc00::/7 because fd00::1 (our synthetic DNS) is within fc00::/7
                            b.excludeRoute(IpPrefix(InetAddress.getByName("fe80::"), 10))
                        }
                        Timber.d("LAN excluded from direct mode VPN routes")
                    } catch (e: Exception) {
                        Timber.w(e, "Failed to exclude LAN routes")
                    }
                }
                val activeOutboundProxy = if (isProxyOutbound) {
                    runBlocking {
                        try {
                            appPrefs.getActiveProxyProfileSnapshot()
                        } catch (_: Exception) {
                            null
                        }
                    }
                } else null
                if (isProxyOutbound && Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                    val proxyHost = activeOutboundProxy?.server?.trim()
                    if (!proxyHost.isNullOrEmpty()) {
                        try {
                            val addrs = InetAddress.getAllByName(proxyHost)
                            for (addr in addrs) {
                                if (addr.isLoopbackAddress) continue
                                val prefix = if (addr is Inet4Address) 32 else 128
                                b.excludeRoute(IpPrefix(addr, prefix))
                                Timber.d("Proxy server $addr excluded from VPN routes")
                            }
                        } catch (e: Exception) {
                            Timber.w(e, "Failed to exclude proxy server $proxyHost from VPN routes")
                        }
                    }
                }
                b
            }

            // Exclude Orbot / Tor daemon packages when Tor SOCKS5 proxy is active to prevent routing loops.
            val torExclusions: Set<String> = if (isProxyOutbound) {
                app.ys.sift.utils.TorConnectHelper.getInstalledTorPackages(vpnService)
            } else {
                emptySet()
            }
            // Keep Sift itself out of the tunnel so app startup, updates and API calls
            // do not go through the VPN. The post-connect probe tests the active path
            // separately. All Go engine outbound sockets still call protect().
            val allExcludedApps = listOf(vpnService.packageName) + whitelistedApps + torExclusions
            for (appPackage in allExcludedApps) {
                try {
                    builder.addDisallowedApplication(appPackage)
                    Timber.d("Excluded from VPN: $appPackage")
                } catch (e: Exception) {
                    Timber.w(e, "Could not exclude $appPackage from VPN")
                }
            }

            // App-scoped WireGuard split tunnel: only the selected apps enter the tunnel.
            val scopedApps = runBlocking { appPrefs.getWgScopedAppsSnapshot() } - allExcludedApps.toSet()
            if (isWg && scopedApps.isNotEmpty()) {
                for (appPackage in scopedApps) {
                    try {
                        builder.addAllowedApplication(appPackage)
                        Timber.d("Allowed into WireGuard split tunnel: $appPackage")
                    } catch (e: Exception) {
                        Timber.w(e, "Could not scope $appPackage to WireGuard tunnel")
                    }
                }
            }

            // A non-bypassable tunnel refuses an app's explicit bind to an underlying
            // network, which is what breaks wireless Android Auto. That is a filtering
            // hole, so it stays off until the user turns it on themselves.
            val allowAppBypass = runBlocking { appPrefs.allowAppBypass.first() }
            if (allowAppBypass) {
                builder.allowBypass()
                Timber.w("App bypass enabled: apps pinned to a network skip filtering")
            }

            // On API 22+ leaving underlying networks unset avoids locking apps onto TRANSPORT_VPN alone.
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.LOLLIPOP_MR1) {
                builder.setUnderlyingNetworks(null)
            }
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
                builder.setMetered(false)
            }

            val pfd = builder.establish()
            if (pfd != null) {
                try {
                    vpnService.setUnderlyingNetworks(null)
                } catch (e: Exception) {
                    Timber.w(e, "Failed to set underlying network on VpnService")
                }
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
                    try {
                        val flags = android.system.Os.fcntlInt(pfd.fileDescriptor, android.system.OsConstants.F_GETFL, 0)
                        android.system.Os.fcntlInt(pfd.fileDescriptor, android.system.OsConstants.F_SETFL, flags or android.system.OsConstants.O_NONBLOCK)
                    } catch (e: Exception) {
                        Timber.w(e, "Failed to set TUN O_NONBLOCK via fcntl")
                    }
                }
                TunnelResult.Success(pfd, resolvedWgConfigJson)
            } else {
                Timber.e("Failed to establish VPN interface")
                TunnelResult.Failure
            }
        } catch (e: Exception) {
            Timber.e(e, "Error establishing VPN")
            TunnelResult.Failure
        }
    }

    private fun resolveWireGuardEndpoints(config: WireGuardConfig): WireGuardConfig {
        val resolvedPeers = config.peers.map { peer ->
            val endpoint = peer.endpoint ?: return@map peer
            val lastColon = endpoint.lastIndexOf(':')
            if (lastColon <= 0) return@map peer

            val rawHost = endpoint.substring(0, lastColon).trim()
            val host = rawHost.removeSurrounding("[", "]")
            val port = endpoint.substring(lastColon + 1).trim()
            if (port.toIntOrNull() == null) return@map peer

            try {
                InetAddress.getByName(host).also {
                    if (it.hostAddress == host) return@map peer
                }
            } catch (_: Exception) { }

            try {
                val addresses = InetAddress.getAllByName(host)
                val resolved = addresses.firstOrNull { it is Inet4Address }
                    ?: addresses.firstOrNull()

                if (resolved != null) {
                    val hostPart = if (resolved is Inet6Address) "[${resolved.hostAddress}]" else resolved.hostAddress
                    val resolvedEndpoint = "$hostPart:$port"
                    Timber.d("WireGuard: resolved endpoint $endpoint -> $resolvedEndpoint")
                    peer.copy(endpoint = resolvedEndpoint)
                } else {
                    Timber.w("WireGuard: no IPs for $host, using hostname as-is")
                    peer
                }
            } catch (e: Exception) {
                Timber.w(e, "WireGuard: DNS resolution failed for $host, using as-is")
                peer
            }
        }

        return config.copy(peers = resolvedPeers)
    }

    private fun addIpv4Routes(builder: VpnService.Builder, excludeLan: Boolean) {
        if (excludeLan) {
            val routes = SubnetDecomposer.lanBypassRoutes
            Timber.d("Applying LAN bypass: adding ${routes.size} decomposed CIDR routes")
            for (route in routes) {
                builder.addRoute(route.ipString, route.prefix)
            }
        } else {
            builder.addRoute("0.0.0.0", 0)
        }
    }

    private fun addIpv6Routes(builder: VpnService.Builder, excludeLan: Boolean) {
        if (excludeLan && Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU) {
            builder.addRoute("2000::", 3)
        } else {
            builder.addRoute("::", 0)
        }
    }
}
