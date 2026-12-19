package app.pwhs.shared.ml

import app.pwhs.shared.data.prefs.MlClassifierPreferences

data class MlClassifierConfig(
    val enabled: Boolean = true,
    val pausedUntilMs: Long = 0L,
    val exceptions: Set<String> = emptySet()
)

suspend fun MlClassifierPreferences.readConfig(): MlClassifierConfig = MlClassifierConfig(
    enabled = getEnabledSnapshot(),
    pausedUntilMs = getPausedUntilSnapshot(),
    exceptions = getExceptionsSnapshot()
)
