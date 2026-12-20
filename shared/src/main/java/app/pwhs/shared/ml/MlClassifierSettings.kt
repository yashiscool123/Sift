package app.pwhs.shared.ml

import app.pwhs.shared.data.prefs.MlClassifierPreferences
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.combine

sealed interface AddExceptionResult {
    data class Added(val domain: String) : AddExceptionResult
    data object Invalid : AddExceptionResult
    data object AlreadyExists : AddExceptionResult
}

class MlClassifierSettings(
    private val prefs: MlClassifierPreferences,
    private val classifier: MlDomainClassifier
) {
    companion object {
        private const val MINUTE_MS = 60_000L
    }

    val config: Flow<MlClassifierConfig> = combine(
        prefs.enabled,
        prefs.pausedUntilMs,
        prefs.exceptions
    ) { enabled, pausedUntilMs, exceptions ->
        val config = MlClassifierConfig(enabled, pausedUntilMs, exceptions)
        classifier.updateConfig(config)
        config
    }

    suspend fun setEnabled(enabled: Boolean) {
        prefs.setEnabled(enabled)
        syncClassifier()
    }

    suspend fun pauseFor(minutes: Int) {
        prefs.setPausedUntil(System.currentTimeMillis() + minutes * MINUTE_MS)
        syncClassifier()
    }

    suspend fun resume() {
        prefs.setPausedUntil(0L)
        syncClassifier()
    }

    suspend fun addException(rawDomain: String): AddExceptionResult {
        val domain = MlDomainClassifier.sanitizeDomainInput(rawDomain)
            ?: return AddExceptionResult.Invalid
        val current = prefs.getExceptionsSnapshot()
        if (current.any { it.equals(domain, ignoreCase = true) }) {
            return AddExceptionResult.AlreadyExists
        }
        prefs.addException(domain)
        syncClassifier()
        return AddExceptionResult.Added(domain)
    }

    suspend fun removeException(domain: String) {
        prefs.removeException(domain)
        syncClassifier()
    }

    suspend fun restoreDynamicRules() {
        val rules = prefs.getDynamicRulesSnapshot().mapNotNull { MlDynamicRule.decode(it) }
        classifier.restoreDynamicRules(rules, prefs.getDismissedRulesSnapshot())
    }

    suspend fun persistDynamicRules() {
        val encoded = classifier.allDynamicRulesSnapshot()
            .map { it.encode() }
            .toSet()
        prefs.setDynamicRules(encoded)
    }

    suspend fun clearDynamicRules() {
        classifier.clearDynamicRules()
        prefs.clearDynamicRules()
    }

    private suspend fun syncClassifier() {
        classifier.updateConfig(prefs.readConfig())
    }
}
