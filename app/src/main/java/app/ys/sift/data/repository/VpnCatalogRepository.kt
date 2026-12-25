package app.ys.sift.data.repository

import android.content.Context
import android.net.Uri
import android.util.Base64
import app.ys.sift.data.datastore.AppPreferences
import app.ys.sift.data.entities.WireGuardProfile
import app.ys.sift.service.AdBlockVpnService
import app.ys.sift.service.RootProxyService
import app.ys.sift.service.VpnState
import app.ys.sift.utils.NodePingResult
import app.ys.sift.utils.ProxyPingTester
import app.ys.sift.utils.VaultCryptoHelper
import app.ys.sift.utils.VpnCredentialCipher
import app.ys.sift.utils.WireGuardConfigParser
import app.ys.sift.utils.WireGuardPingTester
import app.ys.sift.utils.WireGuardValidators
import app.ys.sift.utils.configIssue
import app.ys.shared.data.dao.VpnServerDao
import app.ys.shared.data.entities.ProxyProfile
import app.ys.shared.data.entities.ProxyProtocol
import app.ys.shared.data.entities.VpnServerEntry
import app.ys.shared.utils.ProxyLinkParser
import io.ktor.client.HttpClient
import io.ktor.client.request.get
import io.ktor.client.request.header
import io.ktor.client.statement.bodyAsText
import io.ktor.http.HttpHeaders
import io.ktor.http.isSuccess
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.withContext
import kotlinx.serialization.Serializable
import kotlinx.serialization.decodeFromString
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.io.File
import java.net.InetAddress
import java.util.UUID

@Serializable
data class VpnVaultServer(
    val id: String,
    val name: String,
    val provider: String,
    val application: String = "",
    val country: String = "",
    val countryCode: String = "",
    val host: String,
    val port: Int,
    val protocol: String,
    val requiresAuth: Boolean = false,
    val zeroLogging: Boolean = false,
    val auditUrl: String = "",
    val latencyMs: Long? = null,
    val availabilityPercent: Int? = null,
    val activeSessions: Int = 0,
    val isOnline: Boolean? = null,
    val lastCheckedMs: Long = 0,
    val source: String = "custom",
    val notes: String = "",
    val username: String = "",
    val password: String = "",
    val openVpnConfig: String = "",
    val wireGuardConfig: String = ""
)

@Serializable
data class VpnVaultBackup(
    val version: Int = 1,
    val exportedAt: Long = System.currentTimeMillis(),
    val servers: List<VpnVaultServer> = emptyList()
)

class VpnCatalogRepository(
    private val context: Context,
    private val client: HttpClient,
    private val dao: VpnServerDao,
    private val appPrefs: AppPreferences,
    private val platform: PlatformRepository
) {
    private val connectGuard = VpnCatalogConnectGuard(appPrefs, platform)
    private val configFetcher = VpnCatalogConfigFetcher(client)

    companion object {
        const val VPN_GATE_URL = "https://www.vpngate.net/api/iphone/"
        val VPN_GATE_URLS = listOf(
            VPN_GATE_URL,
            "https://vpngate.net/api/iphone/"
        )
        const val SOURCE_VPNGATE = "vpngate.net"
        const val SOURCE_CUSTOM = "custom"
        val SUPPORTED_PROTOCOLS = listOf(
            "socks5", "socks4", "http", "https", "shadowsocks",
            "trojan", "vless", "vmess", "hysteria2", "tuic", "masque",
            "ssh", "openvpn", "wireguard"
        )
        private val vaultJson = Json {
            ignoreUnknownKeys = true
            encodeDefaults = true
        }

        fun proxyProtocolFor(protocol: String): ProxyProtocol? = when (protocol.lowercase()) {
            "socks5", "socks" -> ProxyProtocol.SOCKS5
            "socks4", "socks4a" -> ProxyProtocol.SOCKS4
            "http" -> ProxyProtocol.HTTP
            "https" -> ProxyProtocol.HTTPS
            "shadowsocks", "ss" -> ProxyProtocol.SHADOWSOCKS
            "trojan" -> ProxyProtocol.TROJAN
            "vless" -> ProxyProtocol.VLESS
            "vmess" -> ProxyProtocol.VMESS
            "hysteria2", "hy2" -> ProxyProtocol.HYSTERIA2
            "tuic" -> ProxyProtocol.TUIC
            "masque" -> ProxyProtocol.MASQUE
            "ssh" -> ProxyProtocol.SSH
            "openvpn" -> ProxyProtocol.OPENVPN
            else -> null
        }

        fun parseOpenVpnRemote(configText: String): Pair<String, Int>? {
            val remoteLine = configText.lineSequence()
                .map { it.trim() }
                .firstOrNull { Regex("^remote\\s+", RegexOption.IGNORE_CASE).containsMatchIn(it) }
                ?: return null
            val parts = remoteLine.split(Regex("\\s+"))
            val host = parts.getOrNull(1)?.takeIf { it.isNotBlank() } ?: return null
            val port = parts.getOrNull(2)?.toIntOrNull()?.takeIf { it in 1..65535 } ?: 1194
            return host to port
        }

        fun isConnectable(entry: VpnServerEntry): Boolean {
            if (entry.host.isBlank()) return false
            val protocol = entry.protocol.lowercase()
            if (entry.proxyConfig.isNotBlank() && proxyProtocolFor(protocol) != null) return true
            return when (protocol) {
                "openvpn" -> entry.openVpnConfig.isNotBlank() || canResolveOpenVpn(entry)
                "wireguard", "awg" -> entry.wireGuardConfig.isNotBlank()
                else -> proxyProtocolFor(protocol) != null
            }
        }

        fun canResolveOpenVpn(entry: VpnServerEntry): Boolean =
            entry.openVpnConfig.isNotBlank() ||
                entry.source == PublicVpnListParser.SOURCE ||
                entry.source == PublicVpnListAllServersParser.SOURCE ||
                entry.source == ProxyFreeOnlyParser.SOURCE
    }

    fun observeServers(): Flow<List<VpnServerEntry>> = dao.getAll()

    suspend fun getServer(id: String): VpnServerEntry? = dao.getById(id)

    suspend fun saveServer(entry: VpnServerEntry) = dao.upsert(entry)

    suspend fun deleteServer(id: String) = dao.deleteById(id)

    fun encryptSecret(plain: String): String = VpnCredentialCipher.encrypt(plain)

    fun decryptSecret(encoded: String): String = VpnCredentialCipher.decrypt(encoded)

    suspend fun refreshFromVpnGate(): Result<Int> = withContext(Dispatchers.IO) {
        runCatching {
            val allParsed = LinkedHashMap<String, VpnServerEntry>()
            var lastError: Throwable? = null
            for (url in VPN_GATE_URLS) {
                try {
                    val response = client.get(url) { header(HttpHeaders.Accept, "text/plain, text/csv") }
                    if (!response.status.isSuccess()) throw IllegalStateException("HTTP ${response.status.value}")
                    parseVpnGateCsv(response.bodyAsText()).forEach { entry ->
                        if (!allParsed.containsKey(entry.id)) allParsed[entry.id] = entry
                    }
                } catch (t: Throwable) {
                    lastError = t
                }
            }
            if (allParsed.isEmpty()) {
                throw lastError ?: IllegalStateException("No VPN servers returned")
            }
            val existing = dao.getAllSync().associateBy { it.id }
            val now = System.currentTimeMillis()
            val updated = allParsed.values.map { entry ->
                val old = existing[entry.id]
                if (old != null) {
                    entry.copy(
                        usernameEnc = old.usernameEnc,
                        passwordEnc = old.passwordEnc,
                        openVpnConfig = entry.openVpnConfig.ifBlank { old.openVpnConfig },
                        wireGuardConfig = entry.wireGuardConfig.ifBlank { old.wireGuardConfig },
                        createdAt = old.createdAt,
                        updatedAt = now
                    )
                } else {
                    entry
                }
            }
            // Keep servers from earlier refreshes so the catalog grows beyond one API page.
            val previouslyKept = existing.values
                .filter { it.source == SOURCE_VPNGATE && it.id !in allParsed.keys }
                .map { it.copy(updatedAt = now) }
            dao.upsertAll(updated + previouslyKept)
            (updated + previouslyKept).size
        }
    }

    suspend fun refreshFromPublicConfigs(): Result<Int> = withContext(Dispatchers.IO) {
        runCatching {
            val entries = PublicVpnConfigImporter(client).fetch()
            if (entries.isEmpty()) throw IllegalStateException("No public VPN configs could be downloaded")
            val existing = dao.getAllSync().associateBy { it.id }
            val now = System.currentTimeMillis()
            val merged = entries.map { entry ->
                val old = existing[entry.id]
                if (old != null) entry.copy(createdAt = old.createdAt, updatedAt = now) else entry
            }
            val mergedIds = merged.map { it.id }.toSet()
            existing.values
                .filter { it.source.startsWith("public:") && it.id !in mergedIds }
                .forEach { dao.deleteById(it.id) }
            dao.upsertAll(merged)
            merged.size
        }
    }

    internal fun parseVpnGateCsv(body: String): List<VpnServerEntry> {
        val now = System.currentTimeMillis()
        return body.lineSequence()
            .map { it.trim() }
            .filter { it.isNotEmpty() && !it.startsWith("*") && !it.startsWith("#") && it.contains(',') }
            .mapNotNull { line ->
                val parts = line.split(',', limit = 15)
                if (parts.size < 15) return@mapNotNull null
                val hostName = parts[0].trim()
                val ip = parts[1].trim()
                if (ip.isEmpty()) return@mapNotNull null
                val configText = runCatching {
                    String(Base64.decode(parts[14].trim(), Base64.DEFAULT), Charsets.UTF_8)
                }.getOrNull().orEmpty()
                if (configText.isBlank()) return@mapNotNull null
                val configLines = configText.lineSequence().map { it.trim() }.toList()
                val (remoteHost, remotePort) = parseOpenVpnRemote(configText) ?: (ip to 1194)
                val proto = configLines.firstOrNull { it.startsWith("proto ") }
                    ?.split(Regex("\\s+"))?.getOrNull(1)?.lowercase() ?: "udp"
                val score = parts[2].trim().toIntOrNull() ?: 0
                val ping = parts[3].trim().toIntOrNull()
                val country = parts[5].trim()
                val countryCode = parts[6].trim().uppercase()
                val sessions = parts[7].trim().toIntOrNull() ?: 0
                val logType = parts[11].trim()
                val operator = parts[12].trim().substringBefore('_').trim().ifEmpty { "VPN Gate" }
                val zeroLogging = logType.equals("no", ignoreCase = true) || logType.contains("no log", ignoreCase = true)
                val noteParts = buildList {
                    if (score > 0) add("Score $score")
                    if (proto.isNotBlank()) add(proto.uppercase())
                }
                VpnServerEntry(
                    id = "vpngate:$ip",
                    name = hostName.ifEmpty { ip },
                    provider = operator,
                    application = "VPN Gate (SoftEther)",
                    country = country,
                    countryCode = countryCode,
                    host = remoteHost,
                    port = remotePort,
                    protocol = "openvpn",
                    requiresAuth = false,
                    zeroLogging = zeroLogging,
                    latencyMs = ping?.toLong(),
                    availabilityPercent = if (sessions > 0) 100 else 0,
                    activeSessions = sessions,
                    isOnline = sessions > 0 || score > 0,
                    lastCheckedMs = now,
                    source = SOURCE_VPNGATE,
                    notes = noteParts.joinToString(" · "),
                    openVpnConfig = configText,
                    createdAt = now,
                    updatedAt = now
                )
            }
            .distinctBy { it.id }
            .toList()
    }

    suspend fun testLatency(entry: VpnServerEntry): NodePingResult = withContext(Dispatchers.IO) {
        val protocol = entry.protocol.lowercase()
        val result = if (entry.host.isBlank()) {
            NodePingResult.Error("No server host")
        } else if ((protocol == "wireguard" || protocol == "awg") && entry.wireGuardConfig.isNotBlank()) {
            val parsed = runCatching { WireGuardConfigParser.parse(entry.wireGuardConfig) }.getOrNull()
            val profile = parsed?.let {
                WireGuardProfile(
                    id = "vpn-${entry.id}",
                    name = entry.name.ifBlank { entry.host },
                    config = it
                )
            }
            if (profile != null) WireGuardPingTester.pingProfile(profile, 4000) else probeTcpOrReachable(entry)
        } else {
            probeTcpOrReachable(entry)
        }
        val online = result is NodePingResult.Success
        val latency = (result as? NodePingResult.Success)?.latencyMs
        val now = System.currentTimeMillis()
        dao.upsert(
            entry.copy(
                latencyMs = latency ?: entry.latencyMs,
                isOnline = online,
                availabilityPercent = if (online) 100 else 0,
                lastCheckedMs = now,
                updatedAt = now
            )
        )
        result
    }

    private suspend fun probeTcpOrReachable(entry: VpnServerEntry): NodePingResult {
        val tcp = ProxyPingTester.ping(entry.host, entry.port, 4000)
        if (tcp is NodePingResult.Success) return tcp
        val start = System.nanoTime()
        val reachable = runCatching { InetAddress.getByName(entry.host).isReachable(4000) }.getOrDefault(false)
        return if (reachable) NodePingResult.Success((System.nanoTime() - start) / 1_000_000) else tcp
    }

    suspend fun connect(entry: VpnServerEntry): Result<String> {
        val protocolName = entry.protocol.lowercase()
        if (protocolName == "wireguard" || protocolName == "awg") {
            return connectWireGuard(entry)
        }
        val protocol = proxyProtocolFor(protocolName)
            ?: return Result.failure(
                IllegalStateException("${entry.protocol.uppercase()} is not supported.")
            )
        if (entry.host.isBlank()) {
            return Result.failure(IllegalStateException("Server host is missing"))
        }
        var effective = entry
        var parsedProxyProfile: ProxyProfile? = null
        if (entry.proxyConfig.isNotBlank() && protocol != ProxyProtocol.OPENVPN) {
            val parsed = ProxyLinkParser.parse(entry.proxyConfig)
                .getOrElse { return Result.failure(IllegalStateException(it.message ?: "Invalid proxy config")) }
            parsedProxyProfile = parsed.copy(
                id = "vpn-${entry.id}",
                name = "${entry.provider.ifEmpty { "VPN" }} - ${entry.country.ifEmpty { entry.name }}",
                tag = entry.countryCode
            )
            effective = entry.copy(host = parsed.server, port = parsed.port)
        } else if (entry.source == PublicVpnListAllServersParser.SOURCE && protocol != ProxyProtocol.OPENVPN) {
            val parsed = withContext(Dispatchers.IO) { configFetcher.resolveProxyProfile(entry) }
                .getOrElse { return Result.failure(it) }
            parsedProxyProfile = parsed
            effective = entry.copy(host = parsed.server, port = parsed.port)
        }
        if (protocol == ProxyProtocol.OPENVPN) {
            val config = if (entry.openVpnConfig.isNotBlank()) {
                entry.openVpnConfig
            } else {
                if (!canResolveOpenVpn(entry)) {
                    return Result.failure(IllegalStateException("OpenVPN config is missing. Refresh the VPN list."))
                }
                val resolved = withContext(Dispatchers.IO) { configFetcher.resolveOpenVpnConfig(entry) }
                    .getOrElse { return Result.failure(it) }
                val now = System.currentTimeMillis()
                val updated = entry.copy(openVpnConfig = resolved, updatedAt = now)
                dao.upsert(updated)
                effective = updated
                resolved
            }
            effective = effective.copy(openVpnConfig = config)
        }
        var username = VpnCredentialCipher.decrypt(effective.usernameEnc)
        var password = VpnCredentialCipher.decrypt(effective.passwordEnc)
        if (protocol == ProxyProtocol.OPENVPN &&
            (effective.source == SOURCE_VPNGATE || effective.source == ProxyFreeOnlyParser.SOURCE) &&
            username.isBlank() && password.isBlank()
        ) {
            username = "vpn"
            password = "vpn"
        }
        val profile = parsedProxyProfile ?: run {
            val noTls = protocol == ProxyProtocol.SOCKS5 || protocol == ProxyProtocol.SOCKS4 ||
                protocol == ProxyProtocol.HTTP || protocol == ProxyProtocol.SSH ||
                protocol == ProxyProtocol.OPENVPN
            val isMasque = protocol == ProxyProtocol.MASQUE
            ProxyProfile(
                id = "vpn-${effective.id}",
                name = "${effective.provider.ifEmpty { "VPN" }} - ${effective.country.ifEmpty { effective.name }}",
                protocol = protocol,
                server = effective.host,
                port = effective.port,
                method = if (protocol == ProxyProtocol.SHADOWSOCKS) "aes-256-gcm" else "",
                password = password,
                uuid = if (protocol == ProxyProtocol.VLESS || protocol == ProxyProtocol.VMESS || protocol == ProxyProtocol.TUIC) {
                    username.ifEmpty { password }
                } else "",
                sni = if (isMasque) effective.host else "",
                security = if (noTls) "none" else "tls",
                network = "tcp",
                alpn = if (isMasque) "h3" else "",
                masquePath = if (isMasque) "/.well-known/masque/ip/*/*/" else "",
                masqueUser = if (isMasque) username else "",
                masquePass = if (isMasque) password else "",
                username = username,
                tag = effective.countryCode,
                openVpnConfig = effective.openVpnConfig
            )
        }
        if (protocol != ProxyProtocol.OPENVPN) {
            val verified = withContext(Dispatchers.IO) { ProxyPingTester.verifyNodeInternet(profile, 6000) }
            if (verified !is NodePingResult.Success) {
                return Result.failure(IllegalStateException("Server did not pass the real internet check. Try another server."))
            }
        }
        val snapshot = connectGuard.capture()
        if (appPrefs.getHttpsFilteringEnabledSnapshot()) {
            appPrefs.setHttpsFilteringEnabled(false)
        }
        appPrefs.addProxyProfile(profile)
        appPrefs.setActiveProxyType(AppPreferences.PROXY_TYPE_SHADOWSOCKS)
        appPrefs.setRoutingMode(AppPreferences.ROUTING_MODE_PROXY_VPN)
        val wasActive = AdBlockVpnService.isRunning || RootProxyService.isRunning ||
            AdBlockVpnService.state.value == VpnState.STARTING || RootProxyService.state.value == VpnState.STARTING
        platform.requestRestart()
        if (!wasActive) platform.requestStart()
        if (!connectGuard.awaitVerifiedConnection()) {
            connectGuard.restore(snapshot, wasActive)
            return Result.failure(
                IllegalStateException("Connection has no real internet access. Restored the previous connection.")
            )
        }
        return Result.success(profile.displayName)
    }

    private suspend fun connectWireGuard(entry: VpnServerEntry): Result<String> {
        if (entry.wireGuardConfig.isBlank()) {
            return Result.failure(IllegalStateException("WireGuard config is missing"))
        }
        val config = try {
            WireGuardConfigParser.parse(entry.wireGuardConfig)
        } catch (e: Exception) {
            return Result.failure(IllegalStateException("Invalid WireGuard config: ${e.message ?: "parse error"}"))
        }
        if (config.peers.none { !it.endpoint.isNullOrBlank() && it.allowedIPs.isNotEmpty() }) {
            return Result.failure(IllegalStateException("WireGuard config needs a peer endpoint and allowed IPs"))
        }
        WireGuardValidators.key(config.interfaceConfig.privateKey, "PrivateKey")?.let {
            return Result.failure(IllegalStateException("Invalid WireGuard config: $it"))
        }
        for (address in config.interfaceConfig.address) {
            val err = if (address.contains('/')) WireGuardValidators.cidr(address) else WireGuardValidators.ip(address)
            if (err != null) {
                return Result.failure(IllegalStateException("Invalid WireGuard config: address $address ($err)"))
            }
        }
        for (peer in config.peers) {
            WireGuardValidators.key(peer.publicKey, "PublicKey")?.let {
                return Result.failure(IllegalStateException("Invalid WireGuard config: $it"))
            }
            val psk = peer.presharedKey
            if (!psk.isNullOrBlank()) {
                WireGuardValidators.key(psk, "PresharedKey")?.let {
                    return Result.failure(IllegalStateException("Invalid WireGuard config: $it"))
                }
            }
            val endpoint = peer.endpoint
            if (!endpoint.isNullOrBlank()) {
                WireGuardValidators.endpoint(endpoint)?.let {
                    return Result.failure(IllegalStateException("Invalid WireGuard config: endpoint $endpoint ($it)"))
                }
            }
        }
        val profileName = entry.name.ifBlank {
            "${entry.provider.ifEmpty { "VPN" }} - ${entry.country.ifEmpty { entry.host }}"
        }
        val profile = WireGuardProfile(
            id = "vpn-${entry.id}",
            name = profileName,
            config = config
        )
        if (profile.configIssue != null) {
            return Result.failure(IllegalStateException("WireGuard config has missing or invalid AllowedIPs"))
        }
        val snapshot = connectGuard.capture()
        if (appPrefs.getHttpsFilteringEnabledSnapshot()) {
            appPrefs.setHttpsFilteringEnabled(false)
        }
        appPrefs.addOrUpdateWgProfile(profile, makeActive = true)
        appPrefs.setActiveProxyType(AppPreferences.PROXY_TYPE_WIREGUARD)
        appPrefs.setRoutingMode(AppPreferences.ROUTING_MODE_PROXY_VPN)
        val wasActive = AdBlockVpnService.isRunning || RootProxyService.isRunning ||
            AdBlockVpnService.state.value == VpnState.STARTING || RootProxyService.state.value == VpnState.STARTING
        platform.requestRestart()
        if (!wasActive) platform.requestStart()
        if (!connectGuard.awaitVerifiedConnection()) {
            connectGuard.restore(snapshot, wasActive)
            return Result.failure(
                IllegalStateException("Connection has no real internet access. Restored the previous connection.")
            )
        }
        return Result.success(profileName)
    }

    suspend fun exportVault(uri: Uri, passphrase: String): Result<Int> = withContext(Dispatchers.IO) {
        runCatching {
            require(passphrase.length >= 8) { "Passphrase must be at least 8 characters" }
            val servers = dao.getAllSync().map { it.toVaultServer() }
            val plain = vaultJson.encodeToString(VpnVaultBackup(servers = servers))
            val encrypted = VaultCryptoHelper.encrypt(plain, passphrase)
            val stream = if (uri.scheme == "file") {
                File(uri.path ?: error("Invalid file path")).outputStream()
            } else {
                context.contentResolver.openOutputStream(uri)
            }
            stream?.use { it.write(encrypted.toByteArray(Charsets.UTF_8)) }
                ?: throw IllegalStateException("Cannot write vault file")
            servers.size
        }
    }

    suspend fun importVault(uri: Uri, passphrase: String): Result<Int> = withContext(Dispatchers.IO) {
        runCatching {
            require(passphrase.isNotEmpty()) { "Passphrase required to unlock vault" }
            val raw = if (uri.scheme == "file") {
                File(uri.path ?: error("Invalid file path")).readText(Charsets.UTF_8)
            } else {
                context.contentResolver.openInputStream(uri)?.bufferedReader(Charsets.UTF_8)?.use { it.readText() }
                    ?: throw IllegalStateException("Cannot read vault file")
            }
            require(VaultCryptoHelper.isEncrypted(raw)) { "Not an encrypted Sift VPN vault" }
            val plain = VaultCryptoHelper.decrypt(raw, passphrase)
            val backup = vaultJson.decodeFromString<VpnVaultBackup>(plain)
            val now = System.currentTimeMillis()
            val entries = backup.servers.map { s ->
                VpnServerEntry(
                    id = s.id.ifBlank { UUID.randomUUID().toString() },
                    name = s.name,
                    provider = s.provider,
                    application = s.application,
                    country = s.country,
                    countryCode = s.countryCode,
                    host = s.host,
                    port = s.port,
                    protocol = s.protocol,
                    requiresAuth = s.requiresAuth,
                    zeroLogging = s.zeroLogging,
                    auditUrl = s.auditUrl,
                    latencyMs = s.latencyMs,
                    availabilityPercent = s.availabilityPercent,
                    activeSessions = s.activeSessions,
                    isOnline = s.isOnline,
                    lastCheckedMs = s.lastCheckedMs,
                    source = s.source,
                    notes = s.notes,
                    usernameEnc = VpnCredentialCipher.encrypt(s.username),
                    passwordEnc = VpnCredentialCipher.encrypt(s.password),
                    openVpnConfig = s.openVpnConfig,
                    wireGuardConfig = s.wireGuardConfig,
                    createdAt = now,
                    updatedAt = now
                )
            }
            dao.upsertAll(entries)
            entries.size
        }
    }

    private fun VpnServerEntry.toVaultServer(): VpnVaultServer = VpnVaultServer(
        id = id,
        name = name,
        provider = provider,
        application = application,
        country = country,
        countryCode = countryCode,
        host = host,
        port = port,
        protocol = protocol,
        requiresAuth = requiresAuth,
        zeroLogging = zeroLogging,
        auditUrl = auditUrl,
        latencyMs = latencyMs,
        availabilityPercent = availabilityPercent,
        activeSessions = activeSessions,
        isOnline = isOnline,
        lastCheckedMs = lastCheckedMs,
        source = source,
        notes = notes,
        username = VpnCredentialCipher.decrypt(usernameEnc),
        password = VpnCredentialCipher.decrypt(passwordEnc),
        openVpnConfig = openVpnConfig,
        wireGuardConfig = wireGuardConfig
    )
}
