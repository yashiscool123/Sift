package app.ys.sift.utils

import android.annotation.SuppressLint
import android.content.Context
import android.net.ConnectivityManager
import android.net.LinkProperties
import android.net.Network
import android.net.NetworkCapabilities
import android.net.NetworkRequest
import android.os.Build
import kotlinx.coroutines.channels.awaitClose
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.callbackFlow
import kotlinx.coroutines.flow.distinctUntilChanged
import timber.log.Timber
import java.net.InetAddress

/** Resolves and observes the active physical connection's DNS servers for System Default DNS. */
object SystemDnsResolver {

    fun isPlaceholderOrInternalDns(raw: String?): Boolean {
        val s = raw?.trim().orEmpty()
        if (s.isEmpty()) return true
        if (s == "0.0.0.0" || s == "::" || s == "::1" || s.startsWith("127.")) return true
        if (s == "100.64.100.1" || s.startsWith("100.64.100.") || s == "fd00::1" || s.startsWith("fd00:")) return true
        return false
    }

    fun resolveDnsServers(context: Context): List<String> {
        val cm = context.getSystemService(Context.CONNECTIVITY_SERVICE) as? ConnectivityManager
            ?: return emptyList()

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M || Build.VERSION.SDK_INT == 0) {
            @SuppressLint("NewApi")
            val active = cm.activeNetwork
            if (active != null) {
                val activeCaps = runCatching { cm.getNetworkCapabilities(active) }.getOrNull()
                if (activeCaps != null &&
                    activeCaps.hasCapability(NetworkCapabilities.NET_CAPABILITY_NOT_VPN) &&
                    activeCaps.hasCapability(NetworkCapabilities.NET_CAPABILITY_INTERNET)
                ) {
                    val servers = extractServers(cm.getLinkProperties(active))
                    if (servers.isNotEmpty()) return servers
                }
            }
        }

        val candidates = runCatching {
            cm.allNetworks.mapNotNull { net ->
                val caps = cm.getNetworkCapabilities(net) ?: return@mapNotNull null
                if (!caps.hasCapability(NetworkCapabilities.NET_CAPABILITY_NOT_VPN) ||
                    !caps.hasCapability(NetworkCapabilities.NET_CAPABILITY_INTERNET)
                ) {
                    return@mapNotNull null
                }
                val priority = when {
                    caps.hasTransport(NetworkCapabilities.TRANSPORT_WIFI) -> 0
                    caps.hasTransport(NetworkCapabilities.TRANSPORT_ETHERNET) -> 1
                    caps.hasTransport(NetworkCapabilities.TRANSPORT_CELLULAR) -> 2
                    else -> 3
                }
                val servers = extractServers(cm.getLinkProperties(net))
                if (servers.isEmpty()) null else priority to servers
            }
        }.getOrDefault(emptyList())

        val prioritized = candidates.minByOrNull { it.first }?.second
        if (!prioritized.isNullOrEmpty()) return prioritized

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M || Build.VERSION.SDK_INT == 0) {
            @SuppressLint("NewApi")
            val active = cm.activeNetwork
            if (active != null) {
                val servers = extractServers(cm.getLinkProperties(active))
                if (servers.isNotEmpty()) return servers
            }
        }
        return emptyList()
    }

    fun extractServers(lp: LinkProperties?): List<String> =
        extractAddresses(lp?.dnsServers.orEmpty())

    fun extractAddresses(addresses: List<InetAddress>): List<String> =
        addresses.mapNotNull { addr ->
            if (addr.isAnyLocalAddress || addr.isLoopbackAddress) return@mapNotNull null
            val raw = addr.hostAddress?.trim().orEmpty()
            if (isPlaceholderOrInternalDns(raw)) null else raw
        }

    fun resolvePair(dnsList: List<String>, configuredFallback: String): Pair<String, String> {
        val filtered = dnsList.map { it.trim() }.filter { !isPlaceholderOrInternalDns(it) }
        val cleanConfiguredFallback = configuredFallback.trim().takeIf { !isPlaceholderOrInternalDns(it) }
        if (filtered.isEmpty()) {
            return "8.8.8.8" to (cleanConfiguredFallback ?: "1.1.1.1")
        }
        val ipv4 = filtered.filter { !it.contains(':') }
        val globalV6 = filtered.filter { it.contains(':') && !it.startsWith("fe80:", ignoreCase = true) }

        val primary = ipv4.firstOrNull()
            ?: globalV6.firstOrNull()
            ?: filtered.first()

        val fallback = ipv4.firstOrNull { !it.equals(primary, ignoreCase = true) }
            ?: globalV6.firstOrNull { !it.equals(primary, ignoreCase = true) }
            ?: cleanConfiguredFallback?.takeIf { !it.equals(primary, ignoreCase = true) }
            ?: if (primary == "1.1.1.1") "8.8.8.8" else "1.1.1.1"

        return primary to fallback
    }

    fun observeDnsServers(context: Context): Flow<List<String>> = callbackFlow {
        val appCtx = context.applicationContext
        val cm = appCtx.getSystemService(Context.CONNECTIVITY_SERVICE) as? ConnectivityManager
        trySend(resolveDnsServers(appCtx))
        if (cm == null) {
            close()
            return@callbackFlow
        }
        val request = NetworkRequest.Builder()
            .addCapability(NetworkCapabilities.NET_CAPABILITY_NOT_VPN)
            .addCapability(NetworkCapabilities.NET_CAPABILITY_INTERNET)
            .build()
        val callback = object : ConnectivityManager.NetworkCallback() {
            override fun onAvailable(network: Network) {
                trySend(resolveDnsServers(appCtx))
            }

            override fun onLost(network: Network) {
                trySend(resolveDnsServers(appCtx))
            }

            override fun onLinkPropertiesChanged(network: Network, linkProperties: LinkProperties) {
                trySend(resolveDnsServers(appCtx))
            }

            override fun onCapabilitiesChanged(network: Network, networkCapabilities: NetworkCapabilities) {
                trySend(resolveDnsServers(appCtx))
            }
        }
        val registered = runCatching {
            cm.registerNetworkCallback(request, callback)
            true
        }.onFailure { e ->
            Timber.w(e, "Failed to register system DNS observer")
        }.getOrDefault(false)

        awaitClose {
            if (registered) {
                runCatching { cm.unregisterNetworkCallback(callback) }
            }
        }
    }.distinctUntilChanged()
}
