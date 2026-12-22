package app.ys.sifttv.data.repository

import android.content.Context
import app.ys.shared.data.dao.FilterListDao
import app.ys.shared.data.entities.FilterList
import app.ys.shared.data.prefs.MlClassifierPreferences
import app.ys.shared.ml.MlDomainClassifier
import app.ys.shared.ml.MlDynamicRule
import app.ys.shared.ml.MlFilterDomainReader
import app.ys.shared.ml.readConfig
import app.ys.sifttv.data.remote.FilterDownloadManager
import app.ys.sifttv.data.remote.RemoteFilterList
import io.ktor.client.HttpClient
import io.ktor.client.request.get
import io.ktor.client.statement.bodyAsChannel
import io.ktor.utils.io.readAvailable
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.Semaphore
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.sync.withPermit
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.Json
import timber.log.Timber
import java.io.File

class FilterListRepository(
    private val context: Context,
    private val filterListDao: FilterListDao,
    private val client: HttpClient,
    private val downloadManager: FilterDownloadManager,
    private val mlPrefs: MlClassifierPreferences? = null,
    private val mlClassifier: MlDomainClassifier = MlDomainClassifier(),
) {

    companion object {
        private const val FILTER_LIST_JSON_URL =
            "https://complier.pwhs.app/api/filters/default"
        private const val BUNDLED_ASSET_PATH = "preset/default_filters.json"
        private val DEFAULT_ENABLED_FILTERS = setOf(
            "AdGuard Mobile Ads filter",
            "AdGuard Mobile App Banners filter",
            "AdGuard Mobile Ads",
        )
    }

    private val jsonParser = Json {
        ignoreUnknownKeys = true
        isLenient = true
        coerceInputValues = true
    }

    @Volatile
    private var adTriePaths: String = ""

    @Volatile
    private var securityTriePaths: String = ""

    @Volatile
    private var adBloomPaths: String = ""

    @Volatile
    private var securityBloomPaths: String = ""

    private val loadMutex = Mutex()

    private val _domainCountFlow = MutableStateFlow(0)
    val domainCountFlow: StateFlow<Int> = _domainCountFlow.asStateFlow()

    fun getAdTriePath(): String = adTriePaths
    fun getSecurityTriePath(): String = securityTriePaths
    fun getAdBloomPath(): String = adBloomPaths
    fun getSecurityBloomPath(): String = securityBloomPaths

    fun getCosmeticCssPath(): String? = null

    fun isBlocked(domain: String): Boolean = mlClassifier.shouldBlock(domain)

    fun hasCustomRule(domain: String): Long =
        if (mlClassifier.shouldBlock(domain)) 1L else -1L

    fun getBlockReason(domain: String): String = mlClassifier.blockReason(domain)

    suspend fun loadMlConfig() {
        val prefs = mlPrefs ?: return
        mlClassifier.updateConfig(prefs.readConfig())
        val persisted = prefs.getDynamicRulesSnapshot().mapNotNull { MlDynamicRule.decode(it) }
        mlClassifier.restoreDynamicRules(persisted, prefs.getDismissedRulesSnapshot())
    }

    suspend fun seedDefaultsIfNeeded() = withContext(Dispatchers.IO) {
        loadMlConfig()
        if (app.ys.sifttv.BuildConfig.IS_STORE) {
            val builtIns = filterListDao.getAllSync().filter { it.isBuiltIn }
            if (builtIns.isNotEmpty()) {
                builtIns.forEach { filterListDao.delete(it) }
                Timber.d("Store flavor: deleted ${builtIns.size} built-in filters")
            }
            return@withContext
        }
        val existingBuiltIns = filterListDao.getAllSync().count { it.isBuiltIn }
        if (existingBuiltIns < 90) {
            seedFromBundledAsset()
        }
        fetchAndSyncRemoteFilterLists()
    }

    private suspend fun seedFromBundledAsset() = withContext(Dispatchers.IO) {
        try {
            val assetJson = context.assets.open(BUNDLED_ASSET_PATH).bufferedReader().use { it.readText() }
            val bundledLists = parseRemoteFilterJson(assetJson)
            if (bundledLists.isNotEmpty()) {
                syncFilterLists(bundledLists, allowDelete = false)
                Timber.d("Seeded ${bundledLists.size} TV filters from bundled asset")
            }
        } catch (e: Exception) {
            Timber.w(e, "Failed to seed TV filters from bundled asset")
        }
    }

    suspend fun fetchAndSyncRemoteFilterLists() = withContext(Dispatchers.IO) {
        if (app.ys.sifttv.BuildConfig.IS_STORE) {
            return@withContext
        }
        try {
            val channel = client.get(FILTER_LIST_JSON_URL).bodyAsChannel()
            val buffer = ByteArray(256 * 1024)
            val output = java.io.ByteArrayOutputStream()
            while (!channel.isClosedForRead) {
                val read = channel.readAvailable(buffer)
                if (read > 0) output.write(buffer, 0, read)
            }
            val jsonString = output.toString(Charsets.UTF_8.name())
            val remoteLists = parseRemoteFilterJson(jsonString)
            if (remoteLists.isEmpty()) return@withContext

            syncFilterLists(remoteLists, allowDelete = true)
        } catch (e: Exception) {
            Timber.e(e, "Failed to fetch remote filter list JSON")
        }
    }

    private suspend fun syncFilterLists(remoteLists: List<RemoteFilterList>, allowDelete: Boolean) {
        val existingLists = filterListDao.getAllSync()
        val existingByName = existingLists.associateBy { it.name }

        for (remote in remoteLists) {
            val existing = existingByName[remote.name]
            val category = if (remote.category == "security") FilterList.CATEGORY_SECURITY else FilterList.CATEGORY_AD
            if (existing != null) {
                filterListDao.update(
                    existing.copy(
                        url = remote.originalUrl ?: "",
                        description = remote.description ?: "",
                        category = category,
                        bloomUrl = remote.bloomUrl,
                        trieUrl = remote.trieUrl,
                        domainCount = remote.ruleCount,
                        ruleCount = remote.ruleCount,
                        originalUrl = remote.originalUrl ?: existing.originalUrl,
                        isBuiltIn = true,
                    )
                )
            } else {
                filterListDao.insert(
                    FilterList(
                        name = remote.name,
                        url = remote.originalUrl ?: "",
                        description = remote.description ?: "",
                        isEnabled = remote.isEnabled || remote.name in DEFAULT_ENABLED_FILTERS,
                        isBuiltIn = remote.isBuiltIn,
                        category = category,
                        ruleCount = remote.ruleCount,
                        bloomUrl = remote.bloomUrl,
                        trieUrl = remote.trieUrl,
                        originalUrl = remote.originalUrl ?: "",
                    )
                )
            }
        }

        if (allowDelete) {
            val remoteNames = remoteLists.map { it.name }.toSet()
            val obsolete = existingLists.filter { it.isBuiltIn && it.name !in remoteNames }
            for (o in obsolete) {
                filterListDao.delete(o)
            }
        }
    }

    private fun parseRemoteFilterJson(json: String): List<RemoteFilterList> {
        return try {
            jsonParser.decodeFromString<List<RemoteFilterList>>(json)
                .filter { it.name.isNotBlank() && it.bloomUrl.isNotBlank() && it.trieUrl.isNotBlank() }
        } catch (e: Exception) {
            Timber.e(e, "Failed to parse remote filter JSON")
            emptyList()
        }
    }

    /**
     * Force re-download all enabled filter files, bypassing cache.
     * Use when files may be corrupt from a previous partial download.
     */
    suspend fun forceReloadAllFilters(): Result<Int> = withContext(Dispatchers.IO) {
        loadMutex.withLock {
            try {
                // Delete all cached filter files
                val filterDir = File(context.filesDir, "remote_filters")
                if (filterDir.exists()) {
                    filterDir.listFiles()?.forEach { it.delete() }
                    Timber.d("Cleared filter cache: ${filterDir.absolutePath}")
                }

                // Re-sync from remote
                fetchAndSyncRemoteFilterLists()
            } catch (e: Exception) {
                Timber.e(e, "Failed to clear and re-sync filters")
            }
        }
        // Now download fresh files (loadMutex released, loadAllEnabledFilters will re-acquire)
        loadAllEnabledFilters(forceDownload = true)
    }

    /** Deletes every cached file that belongs to one filter list. */
    fun deleteFilterCache(filterId: Long) {
        val dir = File(context.filesDir, "remote_filters")
        dir.listFiles()?.forEach { file ->
            if (file.name.startsWith("$filterId.")) {
                if (file.delete()) Timber.d("Removed disabled filter cache: ${file.name}")
            }
        }
    }

    /** Re-reads downloaded filter tries and refreshes ML rules continuously. */
    suspend fun learnFromEnabledFilters(): Int = withContext(Dispatchers.IO) {
        val enabled = filterListDao.getEnabled()
        if (enabled.isEmpty()) return@withContext 0
        val domains = ArrayList<String>()
        val maxDomains = 24_000
        for (filter in enabled) {
            val trieFile = File(context.filesDir, "remote_filters/${filter.id}.trie")
            if (trieFile.exists() && trieFile.length() > 0L) {
                runCatching { MlFilterDomainReader.readDomains(trieFile, 2_500) }
                    .getOrNull()?.let { domains.addAll(it.take(maxDomains - domains.size)) }
            }
            if (domains.size >= maxDomains) break
        }
        if (domains.isEmpty()) return@withContext 0
        loadMlConfig()
        val learned = runCatching { mlClassifier.learnFromFilterDomains(domains, 512) }
            .onFailure { Timber.w(it, "ML learning from enabled filters failed") }
            .getOrDefault(0)
        Timber.d("ML learned $learned rules from ${domains.size} enabled filter domains")
        learned
    }

    suspend fun loadAllEnabledFilters(forceDownload: Boolean = false): Result<Int> = withContext(Dispatchers.IO) {
        loadMutex.withLock {
            loadMlConfig()
            try {
                val enabledLists = filterListDao.getEnabled()
                Timber.d("Enabled filters: ${enabledLists.size}")
                if (enabledLists.isEmpty()) {
                    Timber.d("No enabled filters, clearing all paths")
                    adTriePaths = ""
                    securityTriePaths = ""
                    adBloomPaths = ""
                    securityBloomPaths = ""
                    _domainCountFlow.value = 0
                    return@withContext Result.success(0)
                }

                val adTrieSb = StringBuilder()
                val secTrieSb = StringBuilder()
                val adBloomSb = StringBuilder()
                val secBloomSb = StringBuilder()
                var totalCount = 0
                val learningDomains = ArrayList<String>()
                val maxLearningDomains = 24_000

                val downloadResults = coroutineScope {
                    val gate = Semaphore(4)
                    enabledLists.map { filter ->
                        async(Dispatchers.IO) {
                            gate.withPermit {
                                if (filter.bloomUrl.isEmpty() || filter.trieUrl.isEmpty()) {
                                    Timber.d("Skipping ${filter.name}: empty bloomUrl or trieUrl")
                                    null
                                } else {
                                    Timber.d("Downloading filter: ${filter.name} (force=$forceDownload)")
                                    filter to downloadManager.downloadFilterList(filter, forceUpdate = forceDownload)
                                }
                            }
                        }
                    }.awaitAll().filterNotNull()
                }
                for ((filter, result) in downloadResults) {
                    if (result.isSuccess) {
                        val paths = result.getOrNull() ?: continue
                        Timber.d("  OK: ${filter.name} bloom=${paths.bloomPath}, trie=${paths.triePath}")
                        if (learningDomains.size < maxLearningDomains) {
                            paths.triePath?.let { path ->
                                learningDomains.addAll(
                                    MlFilterDomainReader.readDomains(File(path), 2_500)
                                        .take(maxLearningDomains - learningDomains.size)
                                )
                            }
                        }
                        if (filter.category == FilterList.CATEGORY_SECURITY) {
                            paths.triePath?.let { secTrieSb.append(it).append(",") }
                            paths.bloomPath?.let { secBloomSb.append(it).append(",") }
                        } else {
                            paths.triePath?.let { adTrieSb.append(it).append(",") }
                            paths.bloomPath?.let { adBloomSb.append(it).append(",") }
                        }
                        if (filter.domainCount != filter.ruleCount) {
                            filterListDao.updateStats(
                                id = filter.id,
                                count = filter.ruleCount,
                                timestamp = System.currentTimeMillis(),
                            )
                        }
                        totalCount += filter.ruleCount
                    } else {
                        Timber.e("  FAILED: ${filter.name} - ${result.exceptionOrNull()?.message}")
                    }
                }

                adTriePaths = adTrieSb.toString().trimEnd(',')
                securityTriePaths = secTrieSb.toString().trimEnd(',')
                adBloomPaths = adBloomSb.toString().trimEnd(',')
                securityBloomPaths = secBloomSb.toString().trimEnd(',')

                _domainCountFlow.value = totalCount
                if (learningDomains.isNotEmpty()) {
                    val learned = runCatching {
                        mlClassifier.learnFromFilterDomains(learningDomains, 512)
                    }.onFailure { Timber.w(it, "ML learning from filters failed") }.getOrDefault(0)
                    Timber.d("ML learned $learned rules from ${learningDomains.size} filter domains")
                }
                Result.success(totalCount)
            } catch (e: Exception) {
                Timber.e(e, "Failed to load filters")
                Result.failure(e)
            }
        }
    }
}
