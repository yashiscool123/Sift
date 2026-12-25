package app.ys.sift.data.repository

import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope

data class VpnCatalogSyncSummary(
    val gateCount: Int? = null,
    val publicVpnListCount: Int? = null,
    val proxyFreeOnlyCount: Int? = null,
    val publicFeedCount: Int? = null,
    val x4BNetRangeCount: Int? = null,
    val errors: List<String> = emptyList()
) {
    val hasSuccess: Boolean
        get() = gateCount != null || publicVpnListCount != null || proxyFreeOnlyCount != null ||
            publicFeedCount != null || x4BNetRangeCount != null

    val errorMessage: String?
        get() = if (hasSuccess) null else errors.firstOrNull() ?: "Failed to load VPN server lists"

    val summaryMessage: String
        get() {
            val loaded = buildList {
                gateCount?.let { add("$it from vpngate.net") }
                publicVpnListCount?.let { add("$it from publicvpnlist.com") }
                proxyFreeOnlyCount?.let { add("$it from proxyfreeonly.com") }
                publicFeedCount?.let { add("$it from public proxy feeds") }
                x4BNetRangeCount?.let { add("$it X4BNet VPN ranges") }
            }
            return "Loaded VPN catalog: ${loaded.joinToString(", ")}"
        }
}

class VpnCatalogSyncManager(
    private val repository: VpnCatalogRepository,
    private val publicVpnListRepository: PublicVpnListRepository,
    private val proxyFreeOnlyRepository: ProxyFreeOnlyRepository,
    private val publicFeedRepository: PublicProxyFeedRepository,
    private val x4BNetRepository: X4BNetRepository
) {
    suspend fun syncAll(): VpnCatalogSyncSummary = coroutineScope {
        val gate = async { capture { repository.refreshFromVpnGate() } }
        val publicVpnList = async { capture { publicVpnListRepository.refresh() } }
        val proxyFreeOnly = async { capture { proxyFreeOnlyRepository.refresh() } }
        val publicFeed = async { capture { publicFeedRepository.refresh() } }
        val x4BNet = async { capture { x4BNetRepository.refresh() } }
        val gateResult = gate.await()
        val publicResult = publicVpnList.await()
        val proxyResult = proxyFreeOnly.await()
        val feedResult = publicFeed.await()
        val x4Result = x4BNet.await()
        val errors = listOf(
            "vpngate.net" to gateResult,
            "publicvpnlist.com" to publicResult,
            "proxyfreeonly.com" to proxyResult,
            "public proxy feeds" to feedResult,
            "X4BNet" to x4Result
        ).mapNotNull { (name, result) ->
            result.exceptionOrNull()?.let { "$name: ${it.message ?: "failed"}" }
        }
        VpnCatalogSyncSummary(
            gateCount = gateResult.getOrNull(),
            publicVpnListCount = publicResult.getOrNull(),
            proxyFreeOnlyCount = proxyResult.getOrNull(),
            publicFeedCount = feedResult.getOrNull(),
            x4BNetRangeCount = x4Result.getOrNull(),
            errors = errors
        )
    }

    private suspend fun <T> capture(block: suspend () -> Result<T>): Result<T> =
        try {
            block()
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            Result.failure(e)
        }
}
