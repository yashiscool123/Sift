package app.ys.sift.data.repository

import android.content.Context
import app.ys.shared.data.dao.CustomDnsRuleDao
import app.ys.shared.data.dao.FilterListDao
import app.ys.shared.data.dao.WhitelistDomainDao
import app.ys.shared.data.entities.FilterList
import app.ys.shared.ml.MlDomainClassifier
import app.ys.shared.ml.MlDynamicRule
import app.ys.shared.ml.MlFilterDomainReader
import app.ys.shared.ml.readConfig
import app.ys.sift.data.remote.FilterDownloadManager
import io.ktor.client.HttpClient
import io.ktor.client.request.get
import io.ktor.client.statement.bodyAsChannel
import io.ktor.client.statement.bodyAsText
import io.ktor.utils.io.readAvailable
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.Semaphore
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.sync.withPermit
import kotlinx.coroutines.withContext
import timber.log.Timber
import java.io.File
import java.util.concurrent.ConcurrentHashMap
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow

class FilterListRepository(
    private val context: Context,
    private val filterListDao: FilterListDao,
    private val whitelistDomainDao: WhitelistDomainDao,
    private val customDnsRuleDao: CustomDnsRuleDao,
    private val client: HttpClient,
    private val downloadManager: FilterDownloadManager,
    private val appPreferences: app.ys.sift.data.datastore.AppPreferences? = null,
    private val seeder: FilterListSeeder = FilterListSeeder(context, filterListDao, client, appPreferences),
    private val mlClassifier: MlDomainClassifier = MlDomainClassifier()
) {

    companion object {
        private const val CACHE_DIR = "filter_cache"
        private const val FILTER_CACHE_SCHEMA_MARKER = ".filter_cache_v713"
        private const val COMPILED_SIGNATURE_FILE = ".compiled_signature_v1"
        const val BLOCK_REASON_CUSTOM_RULE = "CUSTOM_RULE"
        const val BLOCK_REASON_FILTER_LIST = "FILTER_LIST"
        const val BLOCK_REASON_SECURITY = "SECURITY"
        const val BLOCK_REASON_FIREWALL = "FIREWALL"
        const val BLOCK_REASON_UPSTREAM_DNS = "upstream_dns"
        const val BLOCK_REASON_ML_PREFIX = "ml_"
    }

    // Paths to pre-compiled binary files for Go Native Engine (CSV strings)
    @Volatile
    private var adTriePaths: String = ""

    @Volatile
    private var securityTriePaths: String = ""

    @Volatile
    private var adBloomPaths: String = ""

    @Volatile
    private var securityBloomPaths: String = ""

    @Volatile
    private var ipBlocklistPaths: String = ""

    fun getIpBlocklistPaths(): String = ipBlocklistPaths

    @Volatile
    private var lastCompiledSignature: String = ""

    private val loadMutex = Mutex()

    init {
        File(context.filesDir, "remote_filters").mkdirs()
    }

    private val whitelistedDomains: MutableSet<String> =
        java.util.Collections.newSetFromMap(ConcurrentHashMap())

    private val allowlistDomains: MutableSet<String> = ConcurrentHashMap.newKeySet()
    private val _allowlistFlow = MutableStateFlow<Set<String>>(emptySet())
    val allowlistFlow: StateFlow<Set<String>> = _allowlistFlow.asStateFlow()

    @Volatile
    private var customRuleMatcher: CustomRuleMatcher = CustomRuleMatcher.EMPTY

    private val _domainCountFlow = MutableStateFlow(0)
    val domainCountFlow: StateFlow<Int> = _domainCountFlow.asStateFlow()
    val domainCount: Int get() = _domainCountFlow.value

    fun getAdTriePath(): String = adTriePaths
    fun getSecurityTriePath(): String = securityTriePaths
    fun getAdBloomPath(): String = adBloomPaths
    fun getSecurityBloomPath(): String = securityBloomPaths

    fun getScriptletsPath(): String? {
        val file = File(context.filesDir, "$CACHE_DIR/scriptlets_combined.txt")
        return if (file.exists() && file.length() > 0) file.absolutePath else null
    }

    fun getCosmeticCssPath(): String? {
        val file = File(context.filesDir, "$CACHE_DIR/cosmetic_rules.css")
        return if (file.exists() && file.length() > 0) file.absolutePath else null
    }

    fun getFilterModulesPath(): String? {
        val file = File(context.filesDir, "$CACHE_DIR/filter_modules.json")
        return if (file.exists() && file.length() > 0) file.absolutePath else null
    }

    /** Returns adPathPatterns from browser_rules.json as newline-separated string. */
    fun getAdPathPatterns(): String {
        return try {
            val json = context.assets.open("browser_rules.json").bufferedReader().use { it.readText() }
            // Simple extraction: find "adPathPatterns":[...] and parse the strings
            val match = """"adPathPatterns"\s*:\s*\[(.*?)]""".toRegex(RegexOption.DOT_MATCHES_ALL)
                .find(json)?.groupValues?.get(1) ?: return ""
            """"(.*?)"""".toRegex().findAll(match)
                .map { it.groupValues[1] }
                .filter { it.isNotBlank() }
                .joinToString("\n")
        } catch (e: Exception) {
            Timber.w(e, "Failed to read ad path patterns from browser_rules.json")
            ""
        }
    }

    private inline fun checkDomainAndParents(
        domain: String,
        checker: (String) -> Boolean
    ): Boolean {
        if (checker(domain)) return true
        var d = domain
        while (d.contains('.')) {
            d = d.substringAfter('.')
            if (checker(d)) return true
            if (checker("*.$d")) return true
        }
        return false
    }

    private fun isAllowlisted(domain: String): Boolean =
        checkDomainAndParents(domain) {
            allowlistDomains.contains(it) || whitelistedDomains.contains(it)
        }

    fun isBlocked(domain: String): Boolean {
        if (isAllowlisted(domain)) return false
        return when (customRuleMatcher.matchGlobal(domain)) {
            CustomRuleMatcher.MATCH_ALLOW -> false
            CustomRuleMatcher.MATCH_BLOCK -> true
            else -> {
                if (checkDomainAndParents(domain) { whitelistedDomains.contains(it) }) return false
                mlClassifier.shouldBlock(domain)
            }
        }
    }

    fun hasCustomRule(domain: String): Long {
        if (isAllowlisted(domain)) return 0L
        return when (customRuleMatcher.matchGlobal(domain)) {
            CustomRuleMatcher.MATCH_ALLOW -> 0L
            CustomRuleMatcher.MATCH_BLOCK -> {
                if (checkDomainAndParents(domain) { whitelistedDomains.contains(it) }) 0L else 1L
            }
            else -> {
                when {
                    checkDomainAndParents(domain) { whitelistedDomains.contains(it) } -> 0L
                    mlClassifier.shouldBlock(domain) -> 1L
                    else -> -1L
                }
            }
        }
    }

    fun checkAppRule(domain: String, packageName: String): Long {
        return customRuleMatcher.matchApp(domain, packageName).toLong()
    }

    fun getBlockReason(domain: String): String {
        if (isAllowlisted(domain)) return ""
        return when (customRuleMatcher.matchGlobal(domain)) {
            CustomRuleMatcher.MATCH_ALLOW -> ""
            CustomRuleMatcher.MATCH_BLOCK -> BLOCK_REASON_CUSTOM_RULE
            else -> mlClassifier.blockReason(domain)
        }
    }

    suspend fun loadCustomRules() {
        val enabledRules = customDnsRuleDao.getEnabledRules()
        val compiled = CustomRuleMatcher.compile(enabledRules)
        customRuleMatcher = compiled
        Timber.d(
            "Loaded ${compiled.globalBlockCount} block + ${compiled.globalAllowCount} allow custom rules, " +
                "${compiled.appRuleSetCount} per-app rule sets"
        )
    }

    suspend fun loadWhitelist() {
        val domains = whitelistDomainDao.getEnabledDomains()
        whitelistedDomains.clear()
        whitelistedDomains.addAll(domains.map { it.lowercase() })
        appPreferences?.ml?.let { mlPrefs ->
            val config = mlPrefs.readConfig()
            // Lightweight Mode has no filter lists, so the ML classifier must always be on.
            val effective = if (isLiteModeEnabled()) config.copy(enabled = true) else config
            mlClassifier.updateConfig(effective)
            val persisted = mlPrefs.getDynamicRulesSnapshot().mapNotNull { MlDynamicRule.decode(it) }
            mlClassifier.restoreDynamicRules(persisted, mlPrefs.getDismissedRulesSnapshot())
        }
        Timber.d("Loaded ${whitelistedDomains.size} whitelisted domains")
    }

    suspend fun seedDefaultsIfNeeded(allowInStore: Boolean = false) = seeder.seedDefaultsIfNeeded(allowInStore)

    suspend fun fetchAndSyncRemoteFilterLists() = seeder.fetchAndSyncRemoteFilterLists()

    internal fun parseRemoteFilterJson(json: String): List<app.ys.sift.data.remote.models.FilterList> =
        seeder.parseFilterJson(json)

    private suspend fun invalidateLegacyFilterCacheIfNeeded() {
        val marker = File(context.filesDir, FILTER_CACHE_SCHEMA_MARKER)
        if (marker.exists()) return
        try {
            File(context.filesDir, CACHE_DIR).deleteRecursively()
            lastCompiledSignature = ""
            val remoteDir = File(context.filesDir, "remote_filters").apply { mkdirs() }
            val allFilters = filterListDao.getAllSync()
            val localFilters = allFilters.filter { it.trieUrl.startsWith("local://") }
            val localIds = localFilters.map { it.id }.toSet()

            remoteDir.listFiles()?.forEach { file ->
                val idPrefix = file.name.substringBefore('.').toLongOrNull()
                if (file.name.endsWith(".modules.json") || idPrefix == null || idPrefix !in localIds) {
                    file.delete()
                }
            }

            val compiler = CustomFilterLocalCompiler(context, client, filterListDao)
            for (filter in localFilters) {
                val rawUrl = filter.originalUrl.ifEmpty { filter.url }.trim()
                if (rawUrl.startsWith("http://") || rawUrl.startsWith("https://")) {
                    runCatching { compiler.recompileOrUpdateLocally(filter) }
                }
            }

            marker.writeText("713")
            Timber.d("Invalidated legacy filter cache and wrote $FILTER_CACHE_SCHEMA_MARKER")
        } catch (t: Throwable) {
            Timber.w(t, "Failed to invalidate legacy filter cache")
        }
    }

    suspend fun loadAllEnabledFilters(): Result<Int> = withContext(Dispatchers.IO) {
        loadMutex.withLock {
            try {
                invalidateLegacyFilterCacheIfNeeded()
                val enabledLists = filterListDao.getEnabled()
                if (enabledLists.isEmpty() || isLiteModeEnabled()) {
                    clearCompiledFilterState()
                    updateAllowlistDomains(emptySet())
                    return@withContext Result.success(0)
                }

                val startTime = System.currentTimeMillis()
                val adTrieSb = StringBuilder()
                val secTrieSb = StringBuilder()
                val adBloomSb = StringBuilder()
                val secBloomSb = StringBuilder()
                val ipsSb = StringBuilder()
                var totalCount = 0
                val learningDomains = ArrayList<String>()
                val maxLearningDomains = 24_000

                val allowlist = mutableSetOf<String>()
                for (filter in enabledLists) {
                    if (filter.category == FilterList.CATEGORY_ALLOWLIST) {
                        allowlist.addAll(loadAllowlistDomainsFor(filter))
                    }
                }
                updateAllowlistDomains(allowlist)

                val downloadable = enabledLists.filter { it.category != FilterList.CATEGORY_ALLOWLIST }
                val downloadResults = coroutineScope {
                    val gate = Semaphore(4)
                    downloadable.map { filter ->
                        async(Dispatchers.IO) {
                            gate.withPermit {
                                val effectiveFilter = if ((filter.bloomUrl.isEmpty() || filter.trieUrl.isEmpty()) && filter.originalUrl.isNotBlank()) {
                                    Timber.d("Compiling built-in filter locally: ${filter.name}")
                                    CustomFilterLocalCompiler(context, client, filterListDao)
                                        .recompileOrUpdateLocally(filter)
                                        .getOrNull() ?: filter
                                } else {
                                    filter
                                }
                                if (effectiveFilter.bloomUrl.isEmpty() || effectiveFilter.trieUrl.isEmpty()) {
                                    Timber.d("Skipping ${effectiveFilter.name}: no pre-compiled URLs")
                                    null
                                } else {
                                    effectiveFilter to downloadManager.downloadFilterList(effectiveFilter, forceUpdate = false)
                                }
                            }
                        }
                    }.awaitAll().filterNotNull()
                }
                for ((effectiveFilter, result) in downloadResults) {
                    if (result.isSuccess) {
                        val paths = result.getOrNull() ?: continue
                        if (learningDomains.size < maxLearningDomains) {
                            paths.triePath?.let { path ->
                                learningDomains.addAll(
                                    MlFilterDomainReader.readDomains(File(path), 2_500)
                                        .take(maxLearningDomains - learningDomains.size)
                                )
                            }
                        }
                        if (effectiveFilter.category == FilterList.CATEGORY_SECURITY) {
                            paths.triePath?.let { secTrieSb.append(it).append(",") }
                            paths.bloomPath?.let { secBloomSb.append(it).append(",") }
                        } else {
                            paths.triePath?.let { adTrieSb.append(it).append(",") }
                            paths.bloomPath?.let { adBloomSb.append(it).append(",") }
                        }
                        paths.ipsPath?.let { ipsSb.append(it).append("\n") }
                        if (effectiveFilter.domainCount != effectiveFilter.ruleCount) {
                            filterListDao.updateStats(
                                id = effectiveFilter.id,
                                count = effectiveFilter.ruleCount,
                                timestamp = System.currentTimeMillis()
                            )
                        }
                        totalCount += effectiveFilter.ruleCount
                    } else {
                        Timber.e("Failed to download filter: ${effectiveFilter.name}")
                    }
                }

                adTriePaths = adTrieSb.toString().trimEnd(',')
                securityTriePaths = secTrieSb.toString().trimEnd(',')
                adBloomPaths = adBloomSb.toString().trimEnd(',')
                securityBloomPaths = secBloomSb.toString().trimEnd(',')
                ipBlocklistPaths = ipsSb.toString().trim()

                val signature = buildSidecarSignature(enabledLists)
                if (isSidecarCacheValid(signature, enabledLists)) {
                    lastCompiledSignature = signature
                    Timber.d("Compiled filter sidecars up-to-date, skipping recompilation")
                } else {
                    compileCosmeticRules(enabledLists)
                    compileScriptletRules(enabledLists)
                    compileModuleRules(enabledLists)
                    if (signature.isNotEmpty()) {
                        val sigFile = File(context.filesDir, "$CACHE_DIR/$COMPILED_SIGNATURE_FILE")
                        sigFile.parentFile?.mkdirs()
                        sigFile.writeText(signature)
                        lastCompiledSignature = signature
                    } else {
                        lastCompiledSignature = ""
                        File(context.filesDir, "$CACHE_DIR/$COMPILED_SIGNATURE_FILE").delete()
                    }
                }

                _domainCountFlow.value = totalCount
                if (learningDomains.isNotEmpty()) {
                    val learned = runCatching {
                        mlClassifier.learnFromFilterDomains(learningDomains, 512)
                    }.onFailure { Timber.w(it, "ML learning from filters failed") }.getOrDefault(0)
                    Timber.d("ML learned $learned rules from ${learningDomains.size} filter domains")
                }
                val elapsed = System.currentTimeMillis() - startTime
                Timber.d("Filter paths loaded in ${elapsed}ms, totalRules=$totalCount")
                Result.success(totalCount)
            } catch (e: Exception) {
                Timber.e(e, "Failed to load filters")
                Result.failure(e)
            }
        }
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
            .filter { it.category != FilterList.CATEGORY_ALLOWLIST }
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
        val learned = runCatching { mlClassifier.learnFromFilterDomains(domains, 512) }
            .onFailure { Timber.w(it, "ML learning from enabled filters failed") }
            .getOrDefault(0)
        Timber.d("ML learned $learned rules from ${domains.size} enabled filter domains")
        learned
    }

    private fun updateAllowlistDomains(domains: Set<String>) {
        allowlistDomains.clear()
        allowlistDomains.addAll(domains)
        _allowlistFlow.value = domains
    }

    private suspend fun loadAllowlistDomainsFor(filter: FilterList): Set<String> {
        val cacheFile = File(context.filesDir, "remote_filters/${filter.id}.allowlist.txt")
        val rawUrls = filter.originalUrl.ifBlank { filter.url }
            .lines()
            .map { it.trim() }
            .filter { it.startsWith("http://") || it.startsWith("https://") }
        val cacheFresh = cacheFile.exists() && cacheFile.length() > 0L &&
            (filter.lastUpdated <= 0L || cacheFile.lastModified() >= filter.lastUpdated)
        if (cacheFresh) {
            return runCatching { parseAllowlistDomains(cacheFile.readText()) }.getOrDefault(emptySet())
        }
        if (rawUrls.isEmpty()) {
            return if (cacheFile.exists()) {
                runCatching { parseAllowlistDomains(cacheFile.readText()) }.getOrDefault(emptySet())
            } else {
                emptySet()
            }
        }
        return try {
            val combined = StringBuilder()
            for (url in rawUrls) {
                combined.append(client.get(url).bodyAsText()).append('\n')
            }
            val text = combined.toString()
            cacheFile.parentFile?.mkdirs()
            cacheFile.writeText(text)
            parseAllowlistDomains(text)
        } catch (e: Exception) {
            Timber.w(e, "Failed to fetch allowlist filter ${filter.name}")
            if (cacheFile.exists()) {
                runCatching { parseAllowlistDomains(cacheFile.readText()) }.getOrDefault(emptySet())
            } else {
                emptySet()
            }
        }
    }

    private fun parseAllowlistDomains(text: String): Set<String> {
        val domains = mutableSetOf<String>()
        for (rawLine in text.lineSequence()) {
            val line = rawLine.trim()
            if (line.isEmpty() || line.startsWith("!") || line.startsWith("#") || line.startsWith("[")) continue
            var token = line
            val parts = line.split(' ', '\t').filter { it.isNotBlank() }
            if (parts.size >= 2 && parts[0].matches(Regex("\\d{1,3}(\\.\\d{1,3}){3}"))) {
                token = parts[1]
            }
            if (token.startsWith("@@")) token = token.removePrefix("@@")
            if (token.startsWith("||")) token = token.removePrefix("||")
            if (token.startsWith("|")) token = token.removePrefix("|")
            token = token.substringBefore('^')
                .substringBefore('$')
                .substringBefore('/')
                .substringBefore('|')
                .trim()
                .lowercase()
            if (token.startsWith("*.")) token = token.removePrefix("*.")
            if (token.isBlank() || token.contains('*') || token.contains(':') || !token.contains('.')) continue
            if (!token.all { it.isLetterOrDigit() || it == '.' || it == '-' || it == '_' }) continue
            domains.add(token)
        }
        return domains
    }

    private suspend fun isLiteModeEnabled(): Boolean =
        runCatching { appPreferences?.getLiteModeSnapshot() == true }.getOrDefault(false)

    private fun clearCompiledFilterState() {
        adTriePaths = ""
        securityTriePaths = ""
        adBloomPaths = ""
        securityBloomPaths = ""
        ipBlocklistPaths = ""
        lastCompiledSignature = ""
        File(context.filesDir, "$CACHE_DIR/cosmetic_rules.css").delete()
        File(context.filesDir, "$CACHE_DIR/cosmetic_engine_merged.css").delete()
        File(context.filesDir, "$CACHE_DIR/scriptlets_combined.txt").delete()
        File(context.filesDir, "$CACHE_DIR/filter_modules.json").delete()
        File(context.filesDir, "$CACHE_DIR/$COMPILED_SIGNATURE_FILE").delete()
        _domainCountFlow.value = 0
    }

    private fun buildSidecarSignature(enabledLists: List<FilterList>): String {
        val sb = StringBuilder()
        for (filter in enabledLists) {
            if (filter.category == FilterList.CATEGORY_SECURITY) continue
            val css = File(context.filesDir, "remote_filters/${filter.id}.css")
            val scr = File(context.filesDir, "remote_filters/${filter.id}.scriptlets")
            val mod = File(context.filesDir, "remote_filters/${filter.id}.modules.json")
            sb.append(filter.id).append(':')
                .append(if (css.exists()) "${css.length()}@${css.lastModified()}" else "0").append(':')
                .append(if (scr.exists()) "${scr.length()}@${scr.lastModified()}" else "0").append(':')
                .append(if (mod.exists()) "${mod.length()}@${mod.lastModified()}" else "0").append(';')
        }
        return sb.toString()
    }

    private fun isSidecarCacheValid(signature: String, enabledLists: List<FilterList>): Boolean {
        if (signature.isEmpty()) return false
        val sigFile = File(context.filesDir, "$CACHE_DIR/$COMPILED_SIGNATURE_FILE")
        if (!sigFile.exists()) {
            lastCompiledSignature = ""
            return false
        }
        val cachedSig = lastCompiledSignature.ifEmpty {
            runCatching { sigFile.readText() }.getOrDefault("")
        }
        if (cachedSig != signature) return false

        val nonSecurity = enabledLists.filter { it.category != FilterList.CATEGORY_SECURITY }
        val expectsCss = nonSecurity.any { filter ->
            File(context.filesDir, "remote_filters/${filter.id}.css").let { it.exists() && it.length() > 0L }
        }
        if (expectsCss && !File(context.filesDir, "$CACHE_DIR/cosmetic_rules.css").exists()) return false

        val expectsScriptlets = nonSecurity.any { filter ->
            File(context.filesDir, "remote_filters/${filter.id}.scriptlets").let { it.exists() && it.length() > 0L }
        }
        if (expectsScriptlets && !File(context.filesDir, "$CACHE_DIR/scriptlets_combined.txt").exists()) return false

        return true
    }

    private suspend fun compileScriptletRules(enabledLists: List<FilterList>) =
        withContext(Dispatchers.IO) {
            val outFile = File(context.filesDir, "$CACHE_DIR/scriptlets_combined.txt")
            val tmpFile = File(context.filesDir, "$CACHE_DIR/scriptlets_combined.txt.tmp")
            try {
                val validLists = enabledLists.filter { it.category != FilterList.CATEGORY_SECURITY }
                if (validLists.isEmpty()) {
                    outFile.delete()
                    tmpFile.delete()
                    return@withContext
                }

                outFile.parentFile?.mkdirs()
                var added = 0
                tmpFile.bufferedWriter().use { writer ->
                    for (filter in validLists) {
                        val f = File(context.filesDir, "remote_filters/${filter.id}.scriptlets")
                        if (f.exists() && f.length() > 0) {
                            f.forEachLine { line ->
                                writer.write(line)
                                writer.write("\n")
                            }
                            added++
                        }
                    }
                }

                if (added > 0) {
                    replaceFileAtomically(tmpFile, outFile)
                    Timber.d("Wrote scriptlets ($added lists, ${outFile.length()} bytes)")
                } else {
                    tmpFile.delete()
                    outFile.delete()
                }
            } catch (t: Throwable) {
                tmpFile.delete()
                Timber.e(t, "Failed to compile scriptlet rules")
            }
        }

    private suspend fun compileCosmeticRules(enabledLists: List<FilterList>) =
        withContext(Dispatchers.IO) {
            val finalCssFile = File(context.filesDir, "$CACHE_DIR/cosmetic_rules.css")
            val tmpCssFile = File(context.filesDir, "$CACHE_DIR/cosmetic_rules.css.tmp")
            try {
                val validLists = enabledLists.filter { it.category != FilterList.CATEGORY_SECURITY }
                if (validLists.isEmpty()) {
                    finalCssFile.delete()
                    tmpCssFile.delete()
                    return@withContext
                }

                finalCssFile.parentFile?.mkdirs()
                var rulesAdded = 0
                tmpCssFile.bufferedWriter().use { writer ->
                    for (filter in validLists) {
                        val cssFile = File(context.filesDir, "remote_filters/${filter.id}.css")
                        if (cssFile.exists() && cssFile.length() > 0) {
                            val linesWritten = FilterDownloadManager.writeInjectableCss(cssFile, writer)
                            if (linesWritten > 0) {
                                rulesAdded++
                            }
                        }
                    }
                }

                if (rulesAdded > 0) {
                    replaceFileAtomically(tmpCssFile, finalCssFile)
                    Timber.d("Wrote cosmetic CSS (${finalCssFile.length()} bytes)")
                } else {
                    tmpCssFile.delete()
                    finalCssFile.delete()
                }
            } catch (t: Throwable) {
                tmpCssFile.delete()
                Timber.e(t, "Failed to compile cosmetic rules")
            }
        }

    private suspend fun compileModuleRules(enabledLists: List<FilterList>) =
        withContext(Dispatchers.IO) {
            val outFile = File(context.filesDir, "$CACHE_DIR/filter_modules.json")
            val tmpFile = File(context.filesDir, "$CACHE_DIR/filter_modules.json.tmp")
            try {
                val validLists = enabledLists.filter { it.category != FilterList.CATEGORY_SECURITY }
                if (validLists.isEmpty()) {
                    outFile.delete()
                    tmpFile.delete()
                    return@withContext
                }

                val json = kotlinx.serialization.json.Json { ignoreUnknownKeys = true; isLenient = true }
                class DomainAccumulator(
                    val css: MutableSet<String> = linkedSetOf(),
                    val cssExceptions: MutableSet<String> = linkedSetOf(),
                    val injectCss: MutableSet<String> = linkedSetOf(),
                    val blockPaths: MutableSet<String> = linkedSetOf(),
                    val removeParams: MutableSet<String> = linkedSetOf()
                )
                val mergedDomains = mutableMapOf<String, DomainAccumulator>()
                val mergedGlobalPaths = linkedSetOf<String>()
                val mergedGlobalCssExceptions = linkedSetOf<String>()
                val mergedGlobalInjectCss = linkedSetOf<String>()
                val mergedGlobalRemoveParams = linkedSetOf<String>()

                for (filter in validLists) {
                    val modFile = File(context.filesDir, "remote_filters/${filter.id}.modules.json")
                    if (!modFile.exists() || modFile.length() == 0L) continue
                    val pkg = runCatching {
                        json.decodeFromString<app.ys.sift.data.models.ModuleRulesPackage>(modFile.readText())
                    }.getOrNull() ?: continue

                    // When a .css sidecar exists, domain##selector rules are already compiled into
                    // cosmetic_rules.css and indexed per-host by Go's CosmeticStore.
                    val hasCssSidecar = File(context.filesDir, "remote_filters/${filter.id}.css")
                        .let { it.exists() && it.length() > 0L }

                    mergedGlobalPaths.addAll(pkg.globalBlockPaths)
                    mergedGlobalCssExceptions.addAll(pkg.globalCssExceptions)
                    mergedGlobalInjectCss.addAll(pkg.globalInjectCss)
                    mergedGlobalRemoveParams.addAll(pkg.globalRemoveParams)

                    for ((domain, rules) in pkg.domains) {
                        val effectiveCss = if (hasCssSidecar) emptyList() else rules.css
                        if (effectiveCss.isEmpty() &&
                            rules.cssExceptions.isEmpty() &&
                            rules.injectCss.isEmpty() &&
                            rules.blockPaths.isEmpty() &&
                            rules.removeParams.isEmpty()
                        ) continue
                        val acc = mergedDomains.getOrPut(domain.lowercase()) { DomainAccumulator() }
                        if (effectiveCss.isNotEmpty()) acc.css.addAll(effectiveCss)
                        if (rules.cssExceptions.isNotEmpty()) acc.cssExceptions.addAll(rules.cssExceptions)
                        if (rules.injectCss.isNotEmpty()) acc.injectCss.addAll(rules.injectCss)
                        if (rules.blockPaths.isNotEmpty()) acc.blockPaths.addAll(rules.blockPaths)
                        if (rules.removeParams.isNotEmpty()) acc.removeParams.addAll(rules.removeParams)
                    }
                }

                val hasAnyRules = mergedDomains.isNotEmpty() ||
                    mergedGlobalPaths.isNotEmpty() ||
                    mergedGlobalCssExceptions.isNotEmpty() ||
                    mergedGlobalInjectCss.isNotEmpty() ||
                    mergedGlobalRemoveParams.isNotEmpty()

                if (hasAnyRules) {
                    val outPkg = app.ys.sift.data.models.ModuleRulesPackage(
                        name = "merged_filters",
                        ruleCount = mergedDomains.size + mergedGlobalPaths.size + mergedGlobalRemoveParams.size,
                        domains = mergedDomains.mapValues { (_, acc) ->
                            app.ys.sift.data.models.DomainModuleRules(
                                css = acc.css.toList(),
                                cssExceptions = acc.cssExceptions.toList(),
                                injectCss = acc.injectCss.toList(),
                                blockPaths = acc.blockPaths.toList(),
                                removeParams = acc.removeParams.toList()
                            )
                        },
                        globalCssExceptions = mergedGlobalCssExceptions.toList(),
                        globalInjectCss = mergedGlobalInjectCss.toList(),
                        globalBlockPaths = mergedGlobalPaths.toList(),
                        globalRemoveParams = mergedGlobalRemoveParams.toList()
                    )
                    outFile.parentFile?.mkdirs()
                    tmpFile.writeText(
                        json.encodeToString(app.ys.sift.data.models.ModuleRulesPackage.serializer(), outPkg)
                    )
                    replaceFileAtomically(tmpFile, outFile)
                    Timber.d("Wrote filter modules (${mergedDomains.size} domains, ${mergedGlobalPaths.size} global paths, ${mergedGlobalRemoveParams.size} global remove_params)")
                } else {
                    tmpFile.delete()
                    outFile.delete()
                }
            } catch (t: Throwable) {
                tmpFile.delete()
                outFile.delete()
                Timber.e(t, "Failed to compile filter module rules")
            }
        }

    private fun replaceFileAtomically(tmpFile: File, targetFile: File) {
        if (!tmpFile.renameTo(targetFile)) {
            tmpFile.copyTo(targetFile, overwrite = true)
            tmpFile.delete()
        }
    }

    suspend fun forceUpdateAllEnabledFilters(
        onProgress: ((completed: Int, total: Int) -> Unit)? = null
    ): Result<Int> = withContext(Dispatchers.IO) {
        try {
            // Sync the latest metadata for all built-in filters to the DB
            fetchAndSyncRemoteFilterLists()

            // Fetch the enabled built-in filters (now with updated ruleCounts and URLs)
            val enabledBuiltIn = filterListDao.getEnabled().filter { it.isBuiltIn }
            val total = enabledBuiltIn.size
            val completed = java.util.concurrent.atomic.AtomicInteger(0)

            val totalCount = coroutineScope {
                val gate = Semaphore(4)
                enabledBuiltIn.map { filter ->
                    async(Dispatchers.IO) {
                        gate.withPermit {
                            val isSuccess = if (filter.bloomUrl.isEmpty() || filter.trieUrl.isEmpty() || filter.trieUrl.startsWith("local://")) {
                                if (filter.originalUrl.isNotBlank()) {
                                    CustomFilterLocalCompiler(context, client, filterListDao)
                                        .recompileOrUpdateLocally(filter)
                                        .isSuccess
                                } else {
                                    downloadManager.downloadFilterList(filter, forceUpdate = true).isSuccess
                                }
                            } else {
                                downloadManager.downloadFilterList(filter, forceUpdate = true).isSuccess
                            }
                            val count = if (isSuccess) {
                                val refreshed = filterListDao.getById(filter.id) ?: filter
                                filterListDao.updateStats(
                                    id = refreshed.id,
                                    count = refreshed.ruleCount,
                                    timestamp = System.currentTimeMillis()
                                )
                                refreshed.ruleCount
                            } else {
                                Timber.e("Failed to force update built-in filter: ${filter.name}")
                                0
                            }
                            onProgress?.invoke(completed.incrementAndGet(), total)
                            count
                        }
                    }
                }.awaitAll().sum()
            }

            // Reload into the Go engine
            invalidateCompiledSidecarCache()
            loadAllEnabledFilters()
            Result.success(totalCount)
        } catch (e: Exception) {
            Timber.e(e, "Failed to force update all enabled filters")
            Result.failure(e)
        }
    }

    private fun invalidateCompiledSidecarCache() {
        lastCompiledSignature = ""
        File(context.filesDir, "$CACHE_DIR/$COMPILED_SIGNATURE_FILE").delete()
    }

    suspend fun updateSingleFilter(filter: FilterList): Result<Int> = withContext(Dispatchers.IO) {
        try {
            if (filter.isBuiltIn) {
                // Fetch the latest remote configs
                fetchAndSyncRemoteFilterLists()

                // Get the updated entity from DB to have the latest ruleCount & URLs
                val updatedFilter = filterListDao.getById(filter.id) ?: filter

                val result = downloadManager.downloadFilterList(updatedFilter, forceUpdate = true)
                if (result.isSuccess) {
                    filterListDao.updateStats(
                        id = updatedFilter.id,
                        count = updatedFilter.ruleCount,
                        timestamp = System.currentTimeMillis()
                    )
                    invalidateCompiledSidecarCache()
                    loadAllEnabledFilters()
                    Result.success(updatedFilter.ruleCount)
                } else {
                    Result.failure(result.exceptionOrNull() ?: Exception("Unknown error"))
                }
            } else {
                val result = downloadManager.downloadFilterList(filter, forceUpdate = true)
                if (result.isSuccess) {
                    filterListDao.updateStats(
                        id = filter.id,
                        count = filter.ruleCount,
                        timestamp = System.currentTimeMillis()
                    )
                    invalidateCompiledSidecarCache()
                    loadAllEnabledFilters()
                    Result.success(filter.ruleCount)
                } else {
                    Result.failure(result.exceptionOrNull() ?: Exception("Unknown error"))
                }
            }
        } catch (e: Exception) {
            Timber.d("Failed to update ${filter.name}: $e")
            Result.failure(e)
        }
    }

    suspend fun findBlockingFilterLists(targetDomain: String): List<String> =
        withContext(Dispatchers.IO) {
            val enabledLists = filterListDao.getEnabled()
            if (enabledLists.isEmpty()) return@withContext emptyList()

            val matchedListNames = mutableListOf<String>()
            for (filter in enabledLists) {
                if (filter.category == FilterList.CATEGORY_ALLOWLIST) continue
                val trieFile = File(context.filesDir, "remote_filters/${filter.id}.trie")
                if (!trieFile.exists() || trieFile.length() == 0L) continue
                try {
                    if (tunnel.Tunnel.checkDomainInTrieFile(trieFile.absolutePath, targetDomain)) {
                        matchedListNames.add(filter.name)
                    }
                } catch (e: Exception) {
                    Timber.e(e, "Error scanning trie for ${filter.name}")
                }
            }
            return@withContext matchedListNames
        }

    suspend fun checkDomainInFilter(filterId: Long, domain: String): Boolean =
        withContext(Dispatchers.IO) {
            val trieFile = File(context.filesDir, "remote_filters/$filterId.trie")
            if (!trieFile.exists() || trieFile.length() == 0L) return@withContext false

            return@withContext try {
                tunnel.Tunnel.checkDomainInTrieFile(trieFile.absolutePath, domain)
            } catch (e: Exception) {
                Timber.e(e, "Error scanning trie for $filterId regarding $domain")
                false
            }
        }

}
