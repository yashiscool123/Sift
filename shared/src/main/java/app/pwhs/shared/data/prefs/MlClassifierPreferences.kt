package app.pwhs.shared.data.prefs

import androidx.datastore.core.DataStore
import androidx.datastore.preferences.core.MutablePreferences
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.booleanPreferencesKey
import androidx.datastore.preferences.core.edit
import androidx.datastore.preferences.core.longPreferencesKey
import androidx.datastore.preferences.core.stringSetPreferencesKey
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.map

class MlClassifierPreferences(private val dataStore: DataStore<Preferences>) {

    companion object {
        val KEY_ENABLED = booleanPreferencesKey("ml_classifier_enabled")
        val KEY_PAUSED_UNTIL = longPreferencesKey("ml_classifier_paused_until")
        val KEY_EXCEPTIONS = stringSetPreferencesKey("ml_classifier_exceptions")
        val KEY_DYNAMIC_RULES = stringSetPreferencesKey("ml_classifier_dynamic_rules")
        val KEY_DISMISSED_RULES = stringSetPreferencesKey("ml_classifier_dismissed_rules")

        fun reset(prefs: MutablePreferences) {
            prefs.remove(KEY_ENABLED)
            prefs.remove(KEY_PAUSED_UNTIL)
            prefs.remove(KEY_EXCEPTIONS)
            prefs.remove(KEY_DYNAMIC_RULES)
            prefs.remove(KEY_DISMISSED_RULES)
        }
    }

    val enabled: Flow<Boolean> = dataStore.data.map { prefs ->
        prefs[KEY_ENABLED] ?: true
    }

    val pausedUntilMs: Flow<Long> = dataStore.data.map { prefs ->
        prefs[KEY_PAUSED_UNTIL] ?: 0L
    }

    val exceptions: Flow<Set<String>> = dataStore.data.map { prefs ->
        prefs[KEY_EXCEPTIONS] ?: emptySet()
    }

    val dynamicRules: Flow<Set<String>> = dataStore.data.map { prefs ->
        prefs[KEY_DYNAMIC_RULES] ?: emptySet()
    }

    val dismissedRules: Flow<Set<String>> = dataStore.data.map { prefs ->
        prefs[KEY_DISMISSED_RULES] ?: emptySet()
    }

    suspend fun getEnabledSnapshot(): Boolean = enabled.first()
    suspend fun getPausedUntilSnapshot(): Long = pausedUntilMs.first()
    suspend fun getExceptionsSnapshot(): Set<String> = exceptions.first()
    suspend fun getDynamicRulesSnapshot(): Set<String> = dynamicRules.first()
    suspend fun getDismissedRulesSnapshot(): Set<String> = dismissedRules.first()

    suspend fun setDynamicRules(encoded: Set<String>) {
        dataStore.edit { prefs -> prefs[KEY_DYNAMIC_RULES] = encoded }
    }

    suspend fun setDismissedRules(domains: Set<String>) {
        dataStore.edit { prefs -> prefs[KEY_DISMISSED_RULES] = domains }
    }

    suspend fun setEnabled(enabled: Boolean) {
        dataStore.edit { prefs -> prefs[KEY_ENABLED] = enabled }
    }

    suspend fun setPausedUntil(epochMs: Long) {
        dataStore.edit { prefs -> prefs[KEY_PAUSED_UNTIL] = epochMs }
    }

    suspend fun addException(domain: String) {
        dataStore.edit { prefs ->
            val current = prefs[KEY_EXCEPTIONS] ?: emptySet()
            prefs[KEY_EXCEPTIONS] = current + domain
        }
    }

    suspend fun removeException(domain: String) {
        dataStore.edit { prefs ->
            val current = prefs[KEY_EXCEPTIONS] ?: emptySet()
            prefs[KEY_EXCEPTIONS] = current - domain
        }
    }

    suspend fun clearDynamicRules() {
        dataStore.edit { prefs -> prefs.remove(KEY_DYNAMIC_RULES) }
    }
}
