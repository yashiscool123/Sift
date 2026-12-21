package app.pwhs.blockads.service

import android.content.Context
import android.net.ConnectivityManager
import android.net.Network
import android.net.NetworkCapabilities
import android.net.NetworkRequest
import android.os.Build
import app.pwhs.blockads.data.datastore.AppPreferences
import app.pwhs.blockads.data.entities.DnsCategory
import app.pwhs.blockads.data.entities.DnsProviders
import app.pwhs.blockads.utils.DnsStampParser
import app.pwhs.shared.data.entities.DnsProtocol
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch
import org.json.JSONArray
import org.json.JSONObject
import timber.log.Timber
import java.util.UUID

/** A rule that applies routing, filter, WireGuard and DNS-provider settings for a network context. */
data class AutoProfileRule(
    val id: String = UUID.randomUUID().toString(),
    val ssid: String = "",
    val matchCellular: Boolean = false,
    val matchRoaming: Boolean = false,
    val routingMode: String = "",
    val protectionLevel: String = "",
    val wireGuardProfileId: String = "",
    val dnsProviderId: String = ""
) {
    fun matches(ssid: String?, cellular: Boolean, roaming: Boolean): Boolean = when {
        this.ssid.isNotBlank() -> ssid != null && ssid.equals(this.ssid, ignoreCase = true)
        matchRoaming -> cellular && roaming
        matchCellular -> cellular
        else -> false
    }

    fun summary(): String {
        val context = when {
            ssid.isNotBlank() -> ssid
            matchRoaming -> "Roaming"
            matchCellular -> "Cellular"
            else -> "Any"
        }
        val parts = buildList {
            if (routingMode.isNotBlank()) add(routingMode)
            if (protectionLevel.isNotBlank()) add(protectionLevel)
            if (wireGuardProfileId.isNotBlank()) add("WireGuard profile")
            if (dnsProviderId.isNotBlank()) add(DnsProviders.getById(dnsProviderId)?.name ?: dnsProviderId)
        }
        return if (parts.isEmpty()) context else "$context · ${parts.joinToString(" / ")}"
    }
}

object AutoProfileStore {
    fun parse(json: String): List<AutoProfileRule> = runCatching {
        val arr = JSONArray(json)
        buildList {
            for (i in 0 until arr.length()) {
                val o = arr.optJSONObject(i) ?: continue
                add(
                    AutoProfileRule(
                        id = o.optString("id").ifBlank { UUID.randomUUID().toString() },
                        ssid = o.optString("ssid"),
                        matchCellular = o.optBoolean("matchCellular"),
                        matchRoaming = o.optBoolean("matchRoaming"),
                        routingMode = o.optString("routingMode"),
                        protectionLevel = o.optString("protectionLevel"),
                        wireGuardProfileId = o.optString("wireGuardProfileId"),
                        dnsProviderId = o.optString("dnsProviderId")
                    )
                )
            }
        }
    }.getOrDefault(emptyList())

    fun serialize(rules: List<AutoProfileRule>): String {
        val arr = JSONArray()
        rules.forEach { r ->
            arr.put(
                JSONObject().apply {
                    put("id", r.id)
                    put("ssid", r.ssid)
                    put("matchCellular", r.matchCellular)
                    put("matchRoaming", r.matchRoaming)
                    put("routingMode", r.routingMode)
                    put("protectionLevel", r.protectionLevel)
                    put("wireGuardProfileId", r.wireGuardProfileId)
                    put("dnsProviderId", r.dnsProviderId)
                }
            )
        }
        return arr.toString()
    }
}

/**
 * Watches the active network and applies the first matching [AutoProfileRule].
 * Rules are opt-in; when disabled the callback stays registered but does nothing.
 */
class AutoProfileManager(
    private val context: Context,
    private val appPrefs: AppPreferences,
    private val onProfileApplied: () -> Unit = {}
) {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private val connectivityManager =
        context.applicationContext.getSystemService(Context.CONNECTIVITY_SERVICE) as? ConnectivityManager
    private var lastSignature: String? = null
    private var lastRuleId: String? = null

    private val callback = object : ConnectivityManager.NetworkCallback() {
        override fun onAvailable(network: Network) = evaluate()
        override fun onLost(network: Network) = evaluate()
        override fun onCapabilitiesChanged(network: Network, caps: NetworkCapabilities) = evaluate()
    }

    @Suppress("DEPRECATION")
    fun start() {
        runCatching {
            val request = NetworkRequest.Builder()
                .addCapability(NetworkCapabilities.NET_CAPABILITY_INTERNET)
                .build()
            connectivityManager?.registerNetworkCallback(request, callback)
        }.onFailure { Timber.w(it, "AutoProfileManager register failed") }
        evaluate()
    }

    fun stop() {
        runCatching { connectivityManager?.unregisterNetworkCallback(callback) }
        scope.cancel()
    }

    private fun evaluate() {
        scope.launch {
            runCatching { applyCurrentContext() }
                .onFailure { Timber.w(it, "AutoProfileManager evaluate failed") }
        }
    }

    @Suppress("DEPRECATION")
    private suspend fun applyCurrentContext() {
        if (!appPrefs.getAutoProfilesEnabledSnapshot()) {
            lastSignature = null
            lastRuleId = null
            return
        }
        val rules = AutoProfileStore.parse(appPrefs.getAutoProfileRulesSnapshot())
        if (rules.isEmpty()) return
        val cm = connectivityManager ?: return
        var cellular = false
        var wifi = false
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
            val network = cm.activeNetwork ?: return
            val caps = cm.getNetworkCapabilities(network) ?: return
            var transportCaps = caps
            if (caps.hasTransport(NetworkCapabilities.TRANSPORT_VPN) &&
                !caps.hasTransport(NetworkCapabilities.TRANSPORT_WIFI) &&
                !caps.hasTransport(NetworkCapabilities.TRANSPORT_CELLULAR)
            ) {
                val physical = runCatching { cm.allNetworks }.getOrNull()
                    ?.mapNotNull { cm.getNetworkCapabilities(it) }
                    ?.firstOrNull {
                        !it.hasTransport(NetworkCapabilities.TRANSPORT_VPN) &&
                            it.hasCapability(NetworkCapabilities.NET_CAPABILITY_INTERNET)
                    }
                if (physical != null) transportCaps = physical
            }
            cellular = transportCaps.hasTransport(NetworkCapabilities.TRANSPORT_CELLULAR)
            wifi = transportCaps.hasTransport(NetworkCapabilities.TRANSPORT_WIFI)
        } else {
            val info = cm.activeNetworkInfo ?: return
            if (!info.isConnected) return
            wifi = info.type == ConnectivityManager.TYPE_WIFI
            cellular = info.type == ConnectivityManager.TYPE_MOBILE
        }
        val roaming = runCatching {
            val tm = context.getSystemService(Context.TELEPHONY_SERVICE) as? android.telephony.TelephonyManager
            tm?.isNetworkRoaming == true
        }.getOrDefault(false)
        val ssid = if (wifi) TrustedNetworkManager.currentWifiInfo(context)?.first else null
        val signature = "$ssid|$cellular|$roaming"
        if (signature == lastSignature) return

        val rule = rules.firstOrNull { it.matches(ssid, cellular, roaming) }
        lastSignature = signature
        if (rule == null || rule.id == lastRuleId) return
        lastRuleId = rule.id
        Timber.i("Auto profile applied: %s", rule.summary())
        if (rule.routingMode.isNotBlank()) appPrefs.setRoutingMode(rule.routingMode)
        if (rule.protectionLevel.isNotBlank()) appPrefs.setProtectionLevel(rule.protectionLevel)
        if (rule.wireGuardProfileId.isNotBlank()) {
            val profiles = appPrefs.getWgProfilesSnapshot()
            if (profiles.any { it.id == rule.wireGuardProfileId }) {
                appPrefs.setActiveWgProfile(rule.wireGuardProfileId)
            }
        }
        if (rule.dnsProviderId.isNotBlank()) {
            applyDnsProvider(rule.dnsProviderId)
        }
        onProfileApplied()
    }

    /** Applies a built-in DNS provider using the same fields as the DNS provider screen. */
    private suspend fun applyDnsProvider(providerId: String) {
        val provider = DnsProviders.getById(providerId) ?: return
        appPrefs.setDnsProviderId(provider.id)
        appPrefs.setUpstreamDns(provider.ipAddress)

        if (provider.odohRelayUrl != null && provider.dohUrl != null) {
            appPrefs.setDnsProtocol(DnsProtocol.ODOH)
            appPrefs.setDohUrl(provider.dohUrl)
            appPrefs.setOdohRelayUrl(provider.odohRelayUrl)
        } else if (provider.dohUrl != null) {
            val dohUrl = provider.dohUrl
            if (DnsStampParser.isStamp(dohUrl)) {
                val parsed = DnsStampParser.parse(dohUrl)
                if (parsed != null) {
                    appPrefs.setDnsProtocol(parsed.protocol)
                    appPrefs.setDohUrl(parsed.url)
                    if (parsed.serverAddr.isNotBlank()) {
                        appPrefs.setUpstreamDns(parsed.serverAddr)
                    }
                } else {
                    appPrefs.setDnsProtocol(DnsProtocol.DOH)
                    appPrefs.setDohUrl(dohUrl)
                }
            } else if (dohUrl.startsWith("quic://", ignoreCase = true)) {
                appPrefs.setDnsProtocol(DnsProtocol.DOQ)
                appPrefs.setDohUrl(dohUrl)
            } else if (dohUrl.startsWith("h3://", ignoreCase = true)) {
                appPrefs.setDnsProtocol(DnsProtocol.DOH3)
                appPrefs.setDohUrl(dohUrl)
            } else {
                appPrefs.setDnsProtocol(DnsProtocol.DOH)
                appPrefs.setDohUrl(dohUrl)
            }
        } else {
            appPrefs.setDnsProtocol(DnsProtocol.PLAIN)
        }

        val currentFallback = appPrefs.fallbackDns.first()
        if (currentFallback.isNotBlank() && currentFallback == provider.ipAddress) {
            val fallbackIp = DnsProviders.getSecondaryIp(provider)
                ?: when (provider.id) {
                    DnsProviders.QUAD9.id, DnsProviders.QUAD9_DOQ.id -> DnsProviders.ADGUARD.ipAddress
                    DnsProviders.ADGUARD.id -> DnsProviders.QUAD9.ipAddress
                    DnsProviders.SYSTEM.id -> DnsProviders.QUAD9.ipAddress
                    else -> DnsProviders.ALL_PROVIDERS.firstOrNull {
                        it.id != provider.id && it.category == DnsCategory.PRIVACY
                    }?.ipAddress ?: DnsProviders.QUAD9.ipAddress
                }
            appPrefs.setFallbackDns(fallbackIp)
        }
    }
}
