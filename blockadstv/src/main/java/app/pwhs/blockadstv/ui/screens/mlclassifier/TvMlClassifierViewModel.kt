package app.pwhs.blockadstv.ui.screens.mlclassifier

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import app.pwhs.blockadstv.R
import app.pwhs.shared.ml.AddExceptionResult
import app.pwhs.shared.ml.MlClassifierSettings
import app.pwhs.shared.ml.MlDomainClassifier
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asSharedFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch

class TvMlClassifierViewModel(
    private val settings: MlClassifierSettings,
    private val classifier: MlDomainClassifier
) : ViewModel() {

    private val _uiState = MutableStateFlow(TvMlClassifierUiState())
    val uiState: StateFlow<TvMlClassifierUiState> = _uiState.asStateFlow()

    private val _effects = MutableSharedFlow<TvMlClassifierEffect>(extraBufferCapacity = 4)
    val effects: SharedFlow<TvMlClassifierEffect> = _effects.asSharedFlow()

    init {
        viewModelScope.launch {
            settings.restoreDynamicRules()
            refreshRuntime()
            settings.config.collect { config ->
                _uiState.update {
                    it.copy(
                        enabled = config.enabled,
                        pausedUntilMs = config.pausedUntilMs,
                        isPaused = config.pausedUntilMs > System.currentTimeMillis(),
                        exceptions = config.exceptions.sorted()
                    )
                }
                refreshRuntime()
            }
        }
    }

    fun processIntent(intent: TvMlClassifierIntent) {
        when (intent) {
            is TvMlClassifierIntent.SetEnabled -> setEnabled(intent.enabled)
            is TvMlClassifierIntent.PauseFor -> pauseFor(intent.minutes)
            TvMlClassifierIntent.Resume -> resume()
            is TvMlClassifierIntent.AddException -> addException(intent.domain)
            is TvMlClassifierIntent.RemoveException -> removeException(intent.domain)
            is TvMlClassifierIntent.RemoveDynamicRule -> removeDynamicRule(intent.domain)
            TvMlClassifierIntent.ClearDynamicRules -> clearDynamicRules()
            TvMlClassifierIntent.Refresh -> refreshRuntime()
        }
    }

    private fun setEnabled(enabled: Boolean) {
        viewModelScope.launch {
            settings.setEnabled(enabled)
            val res = if (enabled) R.string.ml_classifier_enabled_toast else R.string.ml_classifier_disabled_toast
            emitToast(res)
        }
    }

    private fun pauseFor(minutes: Int) {
        viewModelScope.launch {
            settings.pauseFor(minutes)
            emitToast(R.string.ml_classifier_paused_toast)
        }
    }

    private fun resume() {
        viewModelScope.launch {
            settings.resume()
            emitToast(R.string.ml_classifier_resumed_toast)
        }
    }

    private fun addException(rawDomain: String) {
        viewModelScope.launch {
            when (val result = settings.addException(rawDomain)) {
                AddExceptionResult.Invalid -> emitToast(R.string.ml_classifier_exception_invalid)
                AddExceptionResult.AlreadyExists -> emitToast(R.string.ml_classifier_exception_exists)
                is AddExceptionResult.Added -> {
                    refreshRuntime()
                    emitToast(R.string.ml_classifier_exception_added, listOf(result.domain))
                }
            }
        }
    }

    private fun removeException(domain: String) {
        viewModelScope.launch {
            settings.removeException(domain)
            refreshRuntime()
            emitToast(R.string.ml_classifier_exception_removed)
        }
    }

    private fun removeDynamicRule(domain: String) {
        classifier.removeDynamicRule(domain)
        refreshRuntime()
        emitToast(R.string.ml_classifier_dynamic_removed)
    }

    private fun clearDynamicRules() {
        viewModelScope.launch {
            settings.clearDynamicRules()
            refreshRuntime()
            emitToast(R.string.ml_classifier_dynamic_cleared)
        }
    }

    private fun refreshRuntime() {
        val stats = classifier.statsSnapshot()
        _uiState.update {
            it.copy(
                isPaused = it.pausedUntilMs > System.currentTimeMillis(),
                dynamicRules = classifier.dynamicRulesSnapshot(),
                evaluatedCount = stats.evaluated,
                blockedCount = stats.blocked,
                averageLatencyMicros = stats.averageMicros
            )
        }
    }

    private fun emitToast(resId: Int, args: List<Any> = emptyList()) {
        _effects.tryEmit(TvMlClassifierEffect.Toast(resId, args))
    }
}
