package app.ys.shared.ml

import java.util.Collections
import java.util.concurrent.ConcurrentHashMap
import java.util.concurrent.atomic.AtomicLong

data class MlClassifierStats(
    val evaluated: Long = 0L,
    val blocked: Long = 0L,
    val averageMicros: Double = 0.0
)

class MlDomainClassifier(
    private val scorer: MlDomainScorer = MlDomainScorer()
) {
    companion object {
        private const val MAX_DYNAMIC_RULES = 2048
        private const val EVICT_BATCH_SIZE = 256
        private const val DEFAULT_REASON = "ml_classifier"

        fun sanitizeDomainInput(raw: String): String? {
            var value = raw.trim().lowercase()
            value = value.removePrefix("http://").removePrefix("https://")
            value = value.substringBefore('/').substringBefore('?').substringBefore('#')
            while (value.startsWith("*.")) value = value.substring(2)
            value = value.trim('.')
            if (value.isEmpty() || value.length > 253 || value.contains(' ') || !value.contains('.')) return null
            return value
        }
    }

    @Volatile
    private var config = MlClassifierConfig()

    /** Called after a batch of dynamic-rule changes so callers can persist them. */
    @Volatile
    var rulesChangedListener: ((List<MlDynamicRule>) -> Unit)? = null

    @Volatile
    var dismissedChangedListener: ((Set<String>) -> Unit)? = null

    private val dynamicRules = ConcurrentHashMap<String, MlDynamicRule>()
    private val dismissedDomains: MutableSet<String> =
        Collections.newSetFromMap(ConcurrentHashMap<String, Boolean>())

    private val evaluated = AtomicLong(0L)
    private val blocked = AtomicLong(0L)
    private val totalNanos = AtomicLong(0L)

    @Synchronized
    fun updateConfig(updated: MlClassifierConfig) {
        val normalized = updated.copy(exceptions = normalizeExceptions(updated.exceptions))
        val addedExceptions = normalized.exceptions - config.exceptions
        config = normalized
        for (exception in addedExceptions) removeDynamicForException(exception)
    }

    fun shouldBlock(rawDomain: String): Boolean {
        val current = config
        if (!current.enabled || current.pausedUntilMs > System.currentTimeMillis()) return false
        val host = normalizeHost(rawDomain)
        if (host.isEmpty()) return false
        if (current.exceptions.isNotEmpty() && matchesException(host, current.exceptions)) return false

        if (dynamicRules[host] != null) {
            blocked.incrementAndGet()
            return true
        }

        val start = System.nanoTime()
        val packed = scorer.classify(host)
        val elapsed = System.nanoTime() - start
        evaluated.incrementAndGet()
        totalNanos.addAndGet(elapsed)

        if (packed == 0L) return false
        val category = MlCategory.fromCode((packed and 0xFFL).toInt()) ?: return false
        val score = (packed ushr 8).toInt()
        register(MlDynamicRule(host, category, score, System.currentTimeMillis()))
        blocked.incrementAndGet()
        return true
    }

    /** Restores previously persisted dynamic rules on startup without re-running scoring. */
    @Synchronized
    fun restoreDynamicRules(rules: List<MlDynamicRule>, dismissed: Set<String> = emptySet()) {
        if (dismissed.isNotEmpty()) {
            dismissed.mapNotNull { normalizeHost(it).takeIf { host -> host.isNotEmpty() } }
                .forEach { dismissedDomains.add(it) }
        }
        if (dynamicRules.isNotEmpty() || rules.isEmpty()) return
        val current = config
        for (rule in rules) {
            val host = normalizeHost(rule.domain)
            if (host.isEmpty()) continue
            if (current.exceptions.isNotEmpty() && matchesException(host, current.exceptions)) continue
            if (dynamicRules.size >= MAX_DYNAMIC_RULES) break
            dynamicRules.putIfAbsent(host, rule.copy(domain = host))
        }
    }

    /**
     * Learns extra rules from domains in the enabled filter-list database.
     * Each new rule comes from the local scorer, is editable in the ML screen,
     * and is persisted through [rulesChangedListener].
     */
    @Synchronized
    fun learnFromFilterDomains(domains: Iterable<String>, maxNewRules: Int = 512): Int {
        if (maxNewRules <= 0) return 0
        val current = config
        val now = System.currentTimeMillis()
        val seen = HashSet<String>()
        val candidates = ArrayList<MlDynamicRule>()
        for (raw in domains) {
            if (candidates.size >= maxNewRules) break
            val host = normalizeHost(raw)
            if (host.isEmpty() || !host.contains('.')) continue
            if (!seen.add(host) || dynamicRules.containsKey(host) || dismissedDomains.contains(host)) continue
            if (current.exceptions.isNotEmpty() && matchesException(host, current.exceptions)) continue
            val packed = scorer.classify(host)
            if (packed == 0L) continue
            val category = MlCategory.fromCode((packed and 0xFFL).toInt()) ?: continue
            val score = (packed ushr 8).toInt()
            candidates.add(
                MlDynamicRule(
                    host,
                    category,
                    score,
                    now + candidates.size,
                    MlDynamicRule.SOURCE_FILTERS
                )
            )
        }
        if (candidates.isEmpty()) return 0
        var room = MAX_DYNAMIC_RULES - dynamicRules.size
        if (room < candidates.size) {
            evictOldestFilterRules(candidates.size - room)
            room = MAX_DYNAMIC_RULES - dynamicRules.size
        }
        val added = ArrayList<MlDynamicRule>()
        for (rule in candidates) {
            if (added.size >= room) break
            if (dynamicRules.putIfAbsent(rule.domain, rule) == null) added.add(rule)
        }
        if (added.isNotEmpty()) notifyRulesChanged()
        return added.size
    }

    @Synchronized
    private fun evictOldestFilterRules(limit: Int) {
        if (limit <= 0) return
        val oldest = dynamicRules.values
            .filter { it.source == MlDynamicRule.SOURCE_FILTERS }
            .sortedBy { it.createdAtMs }
        var remaining = limit
        for (rule in oldest) {
            if (remaining <= 0) break
            if (dynamicRules.remove(rule.domain, rule)) remaining--
        }
    }

    fun allDynamicRulesSnapshot(): List<MlDynamicRule> = dynamicRules.values.toList()

    fun dismissedDomainsSnapshot(): Set<String> = dismissedDomains.toSet()

    fun notifyRulesChanged() {
        rulesChangedListener?.invoke(allDynamicRulesSnapshot())
    }

    fun notifyDismissedChanged() {
        dismissedChangedListener?.invoke(dismissedDomainsSnapshot())
    }

    fun blockReason(rawDomain: String): String {
        val current = config
        if (!current.enabled || current.pausedUntilMs > System.currentTimeMillis()) return ""
        val host = normalizeHost(rawDomain)
        if (host.isEmpty()) return ""
        if (current.exceptions.isNotEmpty() && matchesException(host, current.exceptions)) return ""
        return dynamicRules[host]?.reason ?: DEFAULT_REASON
    }

    fun removeDynamicRule(domain: String) {
        val host = normalizeHost(domain)
        if (dynamicRules.remove(host) != null) {
            if (host.isNotEmpty()) dismissedDomains.add(host)
            notifyRulesChanged()
            notifyDismissedChanged()
        }
    }

    fun clearDynamicRules() {
        if (dynamicRules.isNotEmpty()) {
            dismissedDomains.addAll(dynamicRules.keys)
            dynamicRules.clear()
            notifyRulesChanged()
            notifyDismissedChanged()
        }
    }

    fun dynamicRulesSnapshot(limit: Int = 100): List<MlDynamicRule> =
        if (dynamicRules.isEmpty()) emptyList()
        else dynamicRules.values.sortedByDescending { it.createdAtMs }.take(limit)

    fun statsSnapshot(): MlClassifierStats {
        val count = evaluated.get()
        return MlClassifierStats(
            evaluated = count,
            blocked = blocked.get(),
            averageMicros = if (count == 0L) 0.0 else totalNanos.get() / count / 1_000.0
        )
    }

    private fun register(rule: MlDynamicRule) {
        if (dynamicRules.putIfAbsent(rule.domain, rule) != null) return
        if (dynamicRules.size > MAX_DYNAMIC_RULES) evictOldest()
        notifyRulesChanged()
    }

    @Synchronized
    private fun evictOldest() {
        if (dynamicRules.size <= MAX_DYNAMIC_RULES) return
        val removeCount = dynamicRules.size - MAX_DYNAMIC_RULES + EVICT_BATCH_SIZE
        val oldest = dynamicRules.entries.sortedBy { it.value.createdAtMs }
        var removed = 0
        for (entry in oldest) {
            if (removed >= removeCount) break
            if (dynamicRules.remove(entry.key) != null) removed++
        }
    }

    private fun removeDynamicForException(exception: String) {
        val iterator = dynamicRules.keys.iterator()
        var removed = false
        while (iterator.hasNext()) {
            val key = iterator.next()
            if (matchesDomainOrSubdomain(key, exception)) {
                dismissedDomains.add(key)
                iterator.remove()
                removed = true
            }
        }
        if (removed) {
            notifyRulesChanged()
            notifyDismissedChanged()
        }
    }

    private fun normalizeExceptions(values: Set<String>): Set<String> {
        if (values.isEmpty()) return emptySet()
        val normalized = HashSet<String>(values.size)
        for (value in values) {
            val domain = normalizeException(value)
            if (domain.isNotEmpty()) normalized.add(domain)
        }
        return normalized
    }

    private fun normalizeException(raw: String): String {
        var domain = normalizeHost(raw)
        while (domain.startsWith("*.")) domain = domain.substring(2)
        return domain.trimStart('.')
    }

    private fun normalizeHost(raw: String): String {
        var start = 0
        var end = raw.length
        while (start < end && raw[start] == ' ') start++
        while (end > start && (raw[end - 1] == ' ' || raw[end - 1] == '.')) end--
        if (start >= end) return ""

        var needsLower = false
        for (index in start until end) {
            val c = raw[index]
            if (c in 'A'..'Z') {
                needsLower = true
                break
            }
        }
        val host = if (start == 0 && end == raw.length) raw else raw.substring(start, end)
        return if (needsLower) host.lowercase() else host
    }

    private fun matchesException(host: String, exceptions: Set<String>): Boolean {
        for (exception in exceptions) {
            if (matchesDomainOrSubdomain(host, exception)) return true
        }
        return false
    }
}
