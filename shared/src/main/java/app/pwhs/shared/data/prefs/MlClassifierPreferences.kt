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

        fun reset(prefs: MutablePreferences) {
            prefs.remove(KEY_ENABLED)
            prefs.remove(KEY_PAUSED_UNTIL)
            prefs.remove(KEY_EXCEPTIONS)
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

    suspend fun getEnabledSnapshot(): Boolean = enabled.first()
    suspend fun getPausedUntilSnapshot(): Long = pausedUntilMs.first()
    suspend fun getExceptionsSnapshot(): Set<String> = exceptions.first()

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
}
