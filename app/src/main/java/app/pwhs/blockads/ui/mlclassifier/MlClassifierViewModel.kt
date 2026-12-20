package app.pwhs.blockads.ui.mlclassifier

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import app.pwhs.blockads.R
import app.pwhs.blockads.ui.event.UiEvent
import app.pwhs.blockads.ui.event.toast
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

class MlClassifierViewModel(
    private val settings: MlClassifierSettings,
    private val classifier: MlDomainClassifier
) : ViewModel() {

    private val _uiState = MutableStateFlow(MlClassifierUiState())
    val uiState: StateFlow<MlClassifierUiState> = _uiState.asStateFlow()

    private val _events = MutableSharedFlow<UiEvent>(extraBufferCapacity = 1)
    val events: SharedFlow<UiEvent> = _events.asSharedFlow()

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

    fun processIntent(intent: MlClassifierUiIntent) {
        when (intent) {
            is MlClassifierUiIntent.SetEnabled -> setEnabled(intent.enabled)
            is MlClassifierUiIntent.PauseFor -> pauseFor(intent.minutes)
            MlClassifierUiIntent.Resume -> resume()
            is MlClassifierUiIntent.AddException -> addException(intent.domain)
            is MlClassifierUiIntent.RemoveException -> removeException(intent.domain)
            is MlClassifierUiIntent.RemoveDynamicRule -> removeDynamicRule(intent.domain)
            MlClassifierUiIntent.ClearDynamicRules -> clearDynamicRules()
            MlClassifierUiIntent.Refresh -> refreshRuntime()
        }
    }

    private fun setEnabled(enabled: Boolean) {
        viewModelScope.launch {
            settings.setEnabled(enabled)
            val res = if (enabled) R.string.ml_classifier_enabled_toast else R.string.ml_classifier_disabled_toast
            _events.toast(res)
        }
    }

    private fun pauseFor(minutes: Int) {
        viewModelScope.launch {
            settings.pauseFor(minutes)
            _events.toast(R.string.ml_classifier_paused_toast)
        }
    }

    private fun resume() {
        viewModelScope.launch {
            settings.resume()
            _events.toast(R.string.ml_classifier_resumed_toast)
        }
    }

    private fun addException(rawDomain: String) {
        viewModelScope.launch {
            when (val result = settings.addException(rawDomain)) {
                AddExceptionResult.Invalid -> _events.toast(R.string.ml_classifier_exception_invalid)
                AddExceptionResult.AlreadyExists -> _events.toast(R.string.ml_classifier_exception_exists)
                is AddExceptionResult.Added -> {
                    refreshRuntime()
                    _events.toast(R.string.ml_classifier_exception_added, listOf(result.domain))
                }
            }
        }
    }

    private fun removeException(domain: String) {
        viewModelScope.launch {
            settings.removeException(domain)
            refreshRuntime()
            _events.toast(R.string.ml_classifier_exception_removed)
        }
    }

    private fun removeDynamicRule(domain: String) {
        classifier.removeDynamicRule(domain)
        refreshRuntime()
        _events.tryEmit(UiEvent.ToastRes(R.string.ml_classifier_dynamic_removed))
    }

    private fun clearDynamicRules() {
        classifier.clearDynamicRules()
        refreshRuntime()
        _events.tryEmit(UiEvent.ToastRes(R.string.ml_classifier_dynamic_cleared))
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
}
