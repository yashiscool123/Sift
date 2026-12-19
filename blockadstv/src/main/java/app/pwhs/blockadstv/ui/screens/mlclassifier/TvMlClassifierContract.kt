package app.pwhs.blockadstv.ui.screens.mlclassifier

import androidx.annotation.StringRes
import app.pwhs.shared.ml.MlDynamicRule

data class TvMlClassifierUiState(
    val enabled: Boolean = true,
    val pausedUntilMs: Long = 0L,
    val isPaused: Boolean = false,
    val exceptions: List<String> = emptyList(),
    val dynamicRules: List<MlDynamicRule> = emptyList(),
    val evaluatedCount: Long = 0L,
    val blockedCount: Long = 0L,
    val averageLatencyMicros: Double = 0.0
)

sealed interface TvMlClassifierIntent {
    data class SetEnabled(val enabled: Boolean) : TvMlClassifierIntent
    data class PauseFor(val minutes: Int) : TvMlClassifierIntent
    data object Resume : TvMlClassifierIntent
    data class AddException(val domain: String) : TvMlClassifierIntent
    data class RemoveException(val domain: String) : TvMlClassifierIntent
    data class RemoveDynamicRule(val domain: String) : TvMlClassifierIntent
    data object ClearDynamicRules : TvMlClassifierIntent
    data object Refresh : TvMlClassifierIntent
}

sealed interface TvMlClassifierEffect {
    data class Toast(@StringRes val resId: Int, val args: List<Any> = emptyList()) : TvMlClassifierEffect
}
