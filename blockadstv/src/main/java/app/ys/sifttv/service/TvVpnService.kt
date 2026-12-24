package app.ys.sifttv.service

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.net.VpnService
import android.os.Build
import android.os.ParcelFileDescriptor
import app.ys.sifttv.MainActivity
import app.ys.sifttv.R
import app.ys.shared.data.dao.DnsLogDao
import app.ys.sifttv.data.datastore.TvPreferences
import app.ys.sifttv.data.repository.FilterListRepository
import app.ys.sifttv.utils.AppNameResolver
import app.ys.sifttv.utils.InternetProbeResult
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.NonCancellable
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.drop
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import kotlinx.coroutines.withTimeoutOrNull
import timber.log.Timber

enum class VpnState {
    STOPPED,
    STARTING,
    RUNNING,
    STOPPING,
}

class TvVpnService : VpnService() {

    companion object {
        private const val NOTIFICATION_ID = 1
        private const val CHANNEL_ID = "sifttv_vpn_channel"
        private const val GO_STOP_TIMEOUT_MS = 2000L
        const val ACTION_START = "app.ys.sifttv.START_VPN"
        const val ACTION_STOP = "app.ys.sifttv.STOP_VPN"
        const val ACTION_RESTART = "app.ys.sifttv.RESTART_VPN"

        private val _state = MutableStateFlow(VpnState.STOPPED)
        val state: StateFlow<VpnState> = _state.asStateFlow()

        val isRunning: Boolean get() = _state.value == VpnState.RUNNING
        val isConnecting: Boolean get() = _state.value == VpnState.STARTING

        @Volatile
        var startTimestamp = 0L
            private set

        fun start(context: Context) {
            val intent = Intent(context, TvVpnService::class.java).apply {
                action = ACTION_START
            }
            androidx.core.content.ContextCompat.startForegroundService(context, intent)
        }

        fun stop(context: Context) {
            val intent = Intent(context, TvVpnService::class.java).apply {
                action = ACTION_STOP
            }
            context.startService(intent)
        }

        fun requestRestart(context: Context) {
            val s = _state.value
            if (s == VpnState.RUNNING || s == VpnState.STARTING) {
                val intent = Intent(context, TvVpnService::class.java).apply {
                    action = ACTION_RESTART
                }
                androidx.core.content.ContextCompat.startForegroundService(context, intent)
            }
        }
    }

    private var vpnInterface: ParcelFileDescriptor? = null
    private var startJob: Job? = null
    private var restartJob: Job? = null
    private val serviceScope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private lateinit var filterRepo: FilterListRepository
    private lateinit var tvPrefs: TvPreferences
    private lateinit var dnsLogDao: DnsLogDao
    private lateinit var firewallManager: TvFirewallManager
    private lateinit var portFirewall: app.ys.sifttv.service.portrules.PortFirewallManager
    private lateinit var goTunnelAdapter: GoTunnelAdapter
    private lateinit var appNameResolver: AppNameResolver

    override fun onCreate() {
        super.onCreate()
        val koin = org.koin.java.KoinJavaComponent.getKoin()
        filterRepo = koin.get()
        tvPrefs = koin.get()
        dnsLogDao = koin.get()
        firewallManager = koin.get()
        portFirewall = koin.get()

        appNameResolver = AppNameResolver(this)
        goTunnelAdapter = GoTunnelAdapter(
            context = this,
            filterRepo = filterRepo,
            dnsLogDao = dnsLogDao,
            scope = serviceScope,
            appNameResolver = appNameResolver,
            firewallManager = firewallManager,
        )
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        when (intent?.action) {
            ACTION_STOP -> {
                stopVpn()
                return START_NOT_STICKY
            }
            ACTION_RESTART -> {
                restartVpn()
                return START_STICKY
            }
            else -> {
                startVpn()
                return START_STICKY
            }
        }
    }

    private fun startVpn() {
        val s = _state.value
        if (s == VpnState.RUNNING || s == VpnState.STARTING) return
        _state.value = VpnState.STARTING

        createNotificationChannel()
        startForeground(NOTIFICATION_ID, buildNotification("Connecting...", "Loading filters..."))

        startJob = serviceScope.launch {
            try {
                // Phase 1: Load filters
                val isFirstDownload = !tvPrefs.filtersDownloaded.first()
                if (isFirstDownload) {
                    Timber.d("Phase 1: First VPN start — force downloading all filters...")
                    filterRepo.forceReloadAllFilters()
                    tvPrefs.setFiltersDownloaded(true)
                } else {
                    Timber.d("Phase 1: Seeding default filters...")
                    filterRepo.seedDefaultsIfNeeded()
                }

                Timber.d("Phase 1: Loading enabled filters...")
                val result = filterRepo.loadAllEnabledFilters()
                val domainCount = result.getOrDefault(0)
                Timber.d("Filters loaded: $domainCount domains")
                Timber.d("Ad trie paths: '${filterRepo.getAdTriePath()}'")
                Timber.d("Security trie paths: '${filterRepo.getSecurityTriePath()}'")
                Timber.d("Ad bloom paths: '${filterRepo.getAdBloomPath()}'")
                Timber.d("Security bloom paths: '${filterRepo.getSecurityBloomPath()}'")

                // Phase 2: Read preferences & firewall rules
                Timber.d("Phase 2: Reading preferences...")
                firewallManager.loadRules()
                portFirewall.seedDefaultsIfNeeded()
                portFirewall.refresh()
                val rawUpstreamDns = tvPrefs.upstreamDns.first()
                val rawFallbackDns = tvPrefs.fallbackDns.first()
                val (upstreamDns, fallbackDns) = resolveEffectiveDnsPair(rawUpstreamDns, rawFallbackDns)
                val dnsProtocol = tvPrefs.dnsProtocol.first()
                val dohUrl = tvPrefs.dohUrl.first()
                val odohRelayUrl = tvPrefs.odohRelayUrl.first()
                val dnsResponseType = tvPrefs.dnsResponseType.first()
                val whitelistedApps = tvPrefs.getWhitelistedAppsSnapshot()
                val routingMode = tvPrefs.getRoutingModeSnapshot()
                val isProxyVpn = routingMode == TvPreferences.ROUTING_MODE_PROXY_VPN
                val activeProxy = if (isProxyVpn) tvPrefs.getActiveProxyProfileSnapshot() else null
                val proxyProtocol = activeProxy?.protocol?.value ?: ""
                val proxyConfigJson = activeProxy?.toEngineJson() ?: ""
                val initialSniRules = app.ys.sifttv.data.model.SniProxyRuleCodec.fromJsonList(
                    tvPrefs.getSniProxyRulesJsonSnapshot()
                )
                // Always route all TV traffic through the local filter tunnel, with or without a proxy.
                val needsFullTunnel = true

                Timber.d("DNS: protocol=$dnsProtocol, primary=$upstreamDns, fallback=$fallbackDns")
                Timber.d("Response type: $dnsResponseType, routingMode: $routingMode, fullTunnel: $needsFullTunnel, proxy: ${activeProxy?.displayName}")

                // Phase 3: Establish VPN
                Timber.d("Phase 3: Establishing VPN tunnel (isProxyVpn=$isProxyVpn, fullTunnel=$needsFullTunnel)...")
                val established = establishVpn(whitelistedApps, isProxyVpn)
                if (!established) {
                    Timber.e("Failed to establish VPN")
                    stopVpn()
                    return@launch
                }

                // Configure Go tunnel engine
                goTunnelAdapter.configureDns(
                    protocol = dnsProtocol.name,
                    primary = upstreamDns,
                    fallback = fallbackDns,
                    dohUrl = dohUrl,
                    odohRelayUrl = odohRelayUrl,
                )
                goTunnelAdapter.setBlockResponseType(dnsResponseType)
                goTunnelAdapter.setSniProxyRules(
                    app.ys.sifttv.data.model.SniProxyRuleCodec.toEngineJson(
                        initialSniRules,
                        packageManager
                    )
                )
                Timber.d("Go engine configured, starting tunnel...")

                // Dynamically update Go Engine tries whenever filters change
                // (e.g. user toggles filters in UI while VPN is running)
                launch {
                    filterRepo.domainCountFlow.drop(1).collectLatest { count ->
                        Timber.d("Filter count changed to $count, hot-reloading tries...")
                        goTunnelAdapter.updateTries()
                        Timber.d("Tries reloaded: ad='${filterRepo.getAdTriePath()}', sec='${filterRepo.getSecurityTriePath()}'")
                    }
                }

                // Dynamically update DNS config whenever DNS settings change
                launch {
                    combine(
                        tvPrefs.dnsProtocol,
                        tvPrefs.upstreamDns,
                        tvPrefs.fallbackDns,
                        tvPrefs.dohUrl,
                        tvPrefs.odohRelayUrl,
                    ) { protocol, primary, fallback, doh, relay ->
                        listOf(protocol.name, primary, fallback, doh, relay)
                    }.drop(1).collectLatest { config ->
                        Timber.d("DNS config changed, hot-updating Go tunnel DNS: $config")
                        goTunnelAdapter.configureDns(
                            protocol = config[0],
                            primary = config[1],
                            fallback = config[2],
                            dohUrl = config[3],
                            odohRelayUrl = config[4],
                        )
                    }
                }

                // Dynamically update DNS response type
                launch {
                    tvPrefs.dnsResponseType.drop(1).collectLatest { responseType ->
                        Timber.d("DNS response type changed to $responseType")
                        goTunnelAdapter.setBlockResponseType(responseType)
                    }
                }

                // Port rules apply live: an edited rule rebuilds the ruleset, no restart.
                launch {
                    portFirewall.observe().collectLatest { lines ->
                        Timber.d("Port rules changed, reapplying to engine")
                        goTunnelAdapter.setPortRules(lines)
                    }
                }

                // Dynamically update SNI proxy rules. The tunnel is always full, so no restart is needed.
                launch {
                    tvPrefs.sniProxyRulesJson.drop(1).collectLatest { raw ->
                        val parsed = app.ys.sifttv.data.model.SniProxyRuleCodec.fromJsonList(raw)
                        goTunnelAdapter.setSniProxyRules(
                            app.ys.sifttv.data.model.SniProxyRuleCodec.toEngineJson(
                                parsed,
                                packageManager
                            )
                        )
                    }
                }

                goTunnelAdapter.setPortRules(portFirewall.lines())

                vpnInterface?.let {
                    goTunnelAdapter.start(
                        vpnInterface = it,
                        socketProtector = { fd ->
                            try { protect(fd) } catch (e: Exception) { false }
                        },
                        proxyProtocol = proxyProtocol,
                        proxyConfigJson = proxyConfigJson,
                        useFullTunnel = needsFullTunnel,
                    )
                }

                withContext(Dispatchers.Main) {
                    val nm = getSystemService(Context.NOTIFICATION_SERVICE) as? NotificationManager
                    nm?.notify(NOTIFICATION_ID, buildNotification("Checking internet...", "Verifying internet access..."))
                }
                delay(350L)
                val internetProbe = runInternetProbe(timeoutMs = 6000)
                if (!internetProbe.ok) {
                    Timber.e("TV VPN connected but the real internet check failed: ${internetProbe.error}")
                    // Keep the selected mode and retry until the user stops filtering.
                    delay(2000L)
                    withContext(Dispatchers.Main) { requestRestart(this@TvVpnService) }
                    return@launch
                }

                _state.value = VpnState.RUNNING
                tvPrefs.setVpnEnabled(true)
                startTimestamp = System.currentTimeMillis()

                withContext(Dispatchers.Main) {
                    val nm = getSystemService(Context.NOTIFICATION_SERVICE) as? NotificationManager
                    val appName = getString(R.string.app_name)
                    val title = if (isProxyVpn) "$appName Proxy Active" else "$appName Active"
                    nm?.notify(
                        NOTIFICATION_ID,
                        buildNotification(title, "$domainCount filter rules loaded")
                    )
                }

                // Recover from a later tunnel or proxy outage: re-check every minute and restart.
                launch {
                    while (isActive && _state.value == VpnState.RUNNING) {
                        delay(60_000L)
                        if (_state.value != VpnState.RUNNING) break
                        val check = runInternetProbe(timeoutMs = 4000)
                        if (!check.ok && _state.value == VpnState.RUNNING) {
                            Timber.w("TV VPN lost real internet access (${check.error}) — restarting")
                            withContext(Dispatchers.Main) { requestRestart(this@TvVpnService) }
                            break
                        }
                    }
                }

            } catch (e: kotlinx.coroutines.CancellationException) {
                throw e
            } catch (e: Exception) {
                Timber.e(e, "VPN startup failed")
                stopVpn()
            }
        }
    }

    private suspend fun runInternetProbe(timeoutMs: Int): InternetProbeResult = try {
        withTimeoutOrNull(timeoutMs + 2000L) {
            goTunnelAdapter.probeInternet(timeoutMs = timeoutMs)
        } ?: InternetProbeResult(ok = false, error = "Internet check timed out")
    } catch (e: kotlinx.coroutines.CancellationException) {
        throw e
    } catch (e: Exception) {
        InternetProbeResult(ok = false, error = e.message ?: "Internet check failed")
    }

    private fun establishVpn(whitelistedApps: Set<String>, isProxyVpn: Boolean): Boolean {
        if (VpnService.prepare(this) != null) {
            Timber.e("VPN not prepared or permission revoked")
            return false
        }

        return try {
            val appName = getString(R.string.app_name)
            val builder = Builder()
                .setSession(if (isProxyVpn) "$appName Proxy" else appName)
                .addAddress("100.64.100.2", 32)
                .addAddress("fd00::2", 128)
                .addDnsServer("100.64.100.1")
                .addDnsServer("fd00::1")
                // Fail closed: no TV app can send traffic outside the local filter tunnel.
                .setBlocking(true)
                .setMtu(1350)
                .addRoute("0.0.0.0", 0)
                .addRoute("::", 0)
                .addRoute("100.64.100.1", 32)
                .addRoute("fd00::1", 128)

            // Keep Sift itself out of the tunnel. The post-connect probe tests
            // the active path separately; the Go engine protects its own sockets.
            val excludedApps = listOf(packageName) + whitelistedApps
            for (appPackage in excludedApps) {
                try {
                    builder.addDisallowedApplication(appPackage)
                    Timber.d("Excluded from VPN: $appPackage")
                } catch (e: Exception) {
                    Timber.w(e, "Could not exclude $appPackage")
                }
            }

            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
                builder.setUnderlyingNetworks(null)
                // VPN networks are metered by default on Android 10+ —
                // inherit meteredness from the underlying network instead,
                // so "Wi-Fi/unmetered only" apps keep working (see #181).
                builder.setMetered(false)
            }

            vpnInterface = builder.establish()
            if (vpnInterface != null) {
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
                    try {
                        val fd = vpnInterface!!.fileDescriptor
                        val flags = android.system.Os.fcntlInt(fd, android.system.OsConstants.F_GETFL, 0)
                        android.system.Os.fcntlInt(
                            fd,
                            android.system.OsConstants.F_SETFL,
                            flags or android.system.OsConstants.O_NONBLOCK
                        )
                        Timber.d("TV TUN file descriptor set to O_NONBLOCK successfully")
                    } catch (e: Exception) {
                        Timber.w(e, "Failed to enforce O_NONBLOCK on TV TUN fd")
                    }
                }
            }
            Timber.d("VPN interface established: ${vpnInterface != null}")
            vpnInterface != null
        } catch (e: Exception) {
            Timber.e(e, "Error establishing VPN")
            false
        }
    }

    private fun restartVpn() {
        startJob?.cancel()
        startJob = null
        restartJob?.cancel()
        _state.value = VpnState.STOPPING
        startTimestamp = 0L

        restartJob = serviceScope.launch(Dispatchers.IO) {
            try { vpnInterface?.close() } catch (_: Exception) {}
            vpnInterface = null

            val goStop = launch(NonCancellable + Dispatchers.IO) { goTunnelAdapter.stop() }
            if (withTimeoutOrNull(GO_STOP_TIMEOUT_MS) { goStop.join() } == null) {
                Timber.w("Go tunnel stop still running after ${GO_STOP_TIMEOUT_MS}ms during restart")
            }

            withContext(Dispatchers.Main) {
                if (_state.value != VpnState.STOPPING) return@withContext
                _state.value = VpnState.STOPPED
                startVpn()
            }
        }
    }

    private fun stopVpn() {
        startJob?.cancel()
        startJob = null
        restartJob?.cancel()
        restartJob = null
        _state.value = VpnState.STOPPING
        startTimestamp = 0L

        serviceScope.launch(Dispatchers.IO) {
            tvPrefs.setVpnEnabled(false)

            // Close TUN fd first so OS tears down routes immediately, even if Go stack drain takes longer.
            try { vpnInterface?.close() } catch (_: Exception) {}
            vpnInterface = null

            val goStop = launch(NonCancellable + Dispatchers.IO) { goTunnelAdapter.stop() }
            if (withTimeoutOrNull(GO_STOP_TIMEOUT_MS) { goStop.join() } == null) {
                Timber.w("Go tunnel stop still running after ${GO_STOP_TIMEOUT_MS}ms — finishing shutdown anyway")
            }

            withContext(Dispatchers.Main) {
                if (_state.value != VpnState.STOPPING) return@withContext
                _state.value = VpnState.STOPPED
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.N) {
                    stopForeground(STOP_FOREGROUND_REMOVE)
                } else {
                    @Suppress("DEPRECATION")
                    stopForeground(true)
                }
                stopSelf()
                Timber.d("VPN stopped")
            }
        }
    }

    override fun onRevoke() {
        Timber.w("VPN revoked by system")
        stopVpn()
        super.onRevoke()
    }

    override fun onDestroy() {
        _state.value = VpnState.STOPPED
        startTimestamp = 0L
        serviceScope.cancel()
        try { vpnInterface?.close() } catch (_: Exception) {}
        vpnInterface = null
        super.onDestroy()
    }

    private fun createNotificationChannel() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            val channel = NotificationChannel(
                CHANNEL_ID,
                "${getString(R.string.app_name)} VPN",
                NotificationManager.IMPORTANCE_LOW,
            ).apply {
                description = "VPN service notification"
                setShowBadge(false)
            }
            (getSystemService(Context.NOTIFICATION_SERVICE) as? NotificationManager)?.createNotificationChannel(channel)
        }
    }

    private fun buildNotification(title: String, text: String): Notification {
        val intent = Intent(this, MainActivity::class.java).apply {
            flags = Intent.FLAG_ACTIVITY_SINGLE_TOP
        }
        val pendingIntent = PendingIntent.getActivity(
            this, 0, intent,
            PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE,
        )

        val stopIntent = Intent(this, TvVpnService::class.java).apply {
            action = ACTION_STOP
        }
        val stopPendingIntent = PendingIntent.getService(
            this, 1, stopIntent,
            PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE,
        )

        val builder = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            Notification.Builder(this, CHANNEL_ID)
        } else {
            @Suppress("DEPRECATION")
            Notification.Builder(this)
        }

        return builder
            .setContentTitle(title)
            .setContentText(text)
            .setSmallIcon(R.mipmap.ic_launcher)
            .setOngoing(true)
            .setContentIntent(pendingIntent)
            .addAction(
                Notification.Action.Builder(null, "Stop", stopPendingIntent).build()
            )
            .build()
    }

    private fun resolveEffectiveDnsPair(rawPrimary: String, rawFallback: String): Pair<String, String> {
        fun isPlaceholder(ip: String): Boolean {
            val s = ip.trim()
            return s.isEmpty() || s == "0.0.0.0" || s == "::" || s == "::1" || s.startsWith("127.")
        }
        val cm = getSystemService(Context.CONNECTIVITY_SERVICE) as? android.net.ConnectivityManager
        val systemServers = if (!isPlaceholder(rawPrimary)) {
            emptyList()
        } else if (cm != null && Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
            val physical = cm.allNetworks.firstOrNull { net ->
                val caps = cm.getNetworkCapabilities(net) ?: return@firstOrNull false
                caps.hasCapability(android.net.NetworkCapabilities.NET_CAPABILITY_NOT_VPN) &&
                    caps.hasCapability(android.net.NetworkCapabilities.NET_CAPABILITY_INTERNET)
            } ?: cm.activeNetwork
            cm.getLinkProperties(physical)?.dnsServers?.mapNotNull { it.hostAddress }
                ?.filter { !isPlaceholder(it) }
                ?: emptyList()
        } else {
            emptyList()
        }
        val primary = if (!isPlaceholder(rawPrimary)) rawPrimary.trim()
        else systemServers.firstOrNull { !it.contains(':') } ?: systemServers.firstOrNull() ?: "9.9.9.9"
        val fallback = if (!isPlaceholder(rawFallback) && rawFallback.trim() != primary) rawFallback.trim()
        else systemServers.firstOrNull { it != primary && !it.contains(':') } ?: if (primary == "1.1.1.1") "9.9.9.9" else "1.1.1.1"
        return primary to fallback
    }
}
