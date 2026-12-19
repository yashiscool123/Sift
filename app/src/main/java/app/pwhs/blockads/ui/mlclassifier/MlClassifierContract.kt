package app.pwhs.blockads.ui.mlclassifier

import app.pwhs.shared.ml.MlDynamicRule

data class MlClassifierUiState(
    val enabled: Boolean = true,
    val pausedUntilMs: Long = 0L,
    val isPaused: Boolean = false,
    val exceptions: List<String> = emptyList(),
    val dynamicRules: List<MlDynamicRule> = emptyList(),
    val evaluatedCount: Long = 0L,
    val blockedCount: Long = 0L,
    val averageLatencyMicros: Double = 0.0
)

sealed interface MlClassifierUiIntent {
    data class SetEnabled(val enabled: Boolean) : MlClassifierUiIntent
    data class PauseFor(val minutes: Int) : MlClassifierUiIntent
    data object Resume : MlClassifierUiIntent
    data class AddException(val domain: String) : MlClassifierUiIntent
    data class RemoveException(val domain: String) : MlClassifierUiIntent
    data class RemoveDynamicRule(val domain: String) : MlClassifierUiIntent
    data object ClearDynamicRules : MlClassifierUiIntent
    data object Refresh : MlClassifierUiIntent
}
