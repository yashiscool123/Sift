package app.pwhs.shared.ml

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

    private val dynamicRules = ConcurrentHashMap<String, MlDynamicRule>()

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

    fun blockReason(rawDomain: String): String {
        val current = config
        if (!current.enabled || current.pausedUntilMs > System.currentTimeMillis()) return ""
        val host = normalizeHost(rawDomain)
        if (host.isEmpty()) return ""
        if (current.exceptions.isNotEmpty() && matchesException(host, current.exceptions)) return ""
        return dynamicRules[host]?.reason ?: DEFAULT_REASON
    }

    fun removeDynamicRule(domain: String) {
        dynamicRules.remove(normalizeHost(domain))
    }

    fun clearDynamicRules() {
        dynamicRules.clear()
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
        while (iterator.hasNext()) {
            if (matchesDomainOrSubdomain(iterator.next(), exception)) iterator.remove()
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
