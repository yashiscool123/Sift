package app.pwhs.blockadstv.ui.screens.mlclassifier

import android.widget.Toast
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalResources
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.Dialog
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.tv.material3.ExperimentalTvMaterial3Api
import androidx.tv.material3.Icon
import androidx.tv.material3.MaterialTheme
import androidx.tv.material3.Text
import app.pwhs.blockadstv.R
import app.pwhs.blockadstv.ui.components.TvTextInput
import app.pwhs.blockadstv.ui.components.rememberInitialFocusRequester
import app.pwhs.blockadstv.ui.theme.NeonGreen
import app.pwhs.blockadstv.ui.theme.TextSecondary
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import org.koin.androidx.compose.koinViewModel
import java.text.DateFormat
import java.util.Date
import java.util.Locale

@OptIn(ExperimentalTvMaterial3Api::class)
@Composable
fun TvMlClassifierScreen(
    onDismiss: () -> Unit,
    viewModel: TvMlClassifierViewModel = koinViewModel(),
) {
    val state by viewModel.uiState.collectAsStateWithLifecycle()
    val context = LocalContext.current
    val resources = LocalResources.current
    var showAddForm by remember { mutableStateOf(false) }
    var domainInput by remember { mutableStateOf("") }
    val firstFocusRequester = rememberInitialFocusRequester()

    LaunchedEffect(viewModel) {
        viewModel.effects.collect { effect ->
            when (effect) {
                is TvMlClassifierEffect.Toast -> {
                    val message = if (effect.args.isEmpty()) {
                        resources.getString(effect.resId)
                    } else {
                        resources.getString(effect.resId, *effect.args.toTypedArray())
                    }
                    Toast.makeText(context, message, Toast.LENGTH_SHORT).show()
                }
            }
        }
    }

    LaunchedEffect(viewModel) {
        while (isActive) {
            viewModel.processIntent(TvMlClassifierIntent.Refresh)
            delay(1_000)
        }
    }

    val submitException: () -> Unit = {
        viewModel.processIntent(TvMlClassifierIntent.AddException(domainInput))
        domainInput = ""
        showAddForm = false
    }

    Dialog(onDismissRequest = onDismiss) {
        Column(
            modifier = Modifier
                .width(1040.dp)
                .height(700.dp)
                .clip(RoundedCornerShape(16.dp))
                .background(MaterialTheme.colorScheme.surface)
                .border(1.dp, MaterialTheme.colorScheme.surfaceVariant, RoundedCornerShape(16.dp))
                .padding(28.dp),
        ) {
            MlHeader(onDismiss)
            Spacer(Modifier.height(14.dp))

            LazyColumn(
                modifier = Modifier.fillMaxSize(),
                verticalArrangement = Arrangement.spacedBy(8.dp),
            ) {
                item(key = "status") { MlStatusCard(state) }
                item(key = "controls") {
                    MlToggleRow(
                        title = stringResource(R.string.ml_classifier_enable),
                        subtitle = stringResource(R.string.ml_classifier_enable_desc),
                        checked = state.enabled,
                        onClick = {
                            viewModel.processIntent(TvMlClassifierIntent.SetEnabled(!state.enabled))
                        },
                        modifier = Modifier.focusRequester(firstFocusRequester),
                    )
                }
                item(key = "pause") { MlPauseSection(state, viewModel::processIntent) }
                item(key = "exc_header") {
                    MlSectionTitle(
                        title = stringResource(R.string.ml_classifier_exceptions_title),
                        description = stringResource(R.string.ml_classifier_exceptions_desc),
                    )
                }
                if (state.exceptions.isEmpty()) {
                    item(key = "exc_empty") { MlEmptyText(stringResource(R.string.ml_classifier_exceptions_empty)) }
                } else {
                    items(state.exceptions, key = { "exc_$it" }) { domain ->
                        MlExceptionRow(domain) {
                            viewModel.processIntent(TvMlClassifierIntent.RemoveException(domain))
                        }
                    }
                }
                item(key = "exc_add") {
                    Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        MlActionChip(
                            label = stringResource(
                                if (showAddForm) R.string.ml_classifier_cancel else R.string.ml_classifier_add_exception
                            ),
                            onClick = {
                                showAddForm = !showAddForm
                                if (!showAddForm) domainInput = ""
                            },
                        )
                    }
                }
                if (showAddForm) {
                    item(key = "exc_form") {
                        MlAddExceptionForm(
                            domain = domainInput,
                            onDomainChange = { domainInput = it.take(253) },
                            onDone = submitException,
                            onSave = submitException,
                            onCancel = {
                                showAddForm = false
                                domainInput = ""
                            },
                        )
                    }
                }
                item(key = "dyn_header") {
                    MlSectionTitle(
                        title = stringResource(R.string.ml_classifier_dynamic_title),
                        description = stringResource(R.string.ml_classifier_dynamic_desc),
                        action = if (state.dynamicRules.isNotEmpty()) {
                            {
                                MlActionChip(
                                    label = stringResource(R.string.ml_classifier_dynamic_clear),
                                    onClick = { viewModel.processIntent(TvMlClassifierIntent.ClearDynamicRules) },
                                )
                            }
                        } else null,
                    )
                }
                if (state.dynamicRules.isEmpty()) {
                    item(key = "dyn_empty") { MlEmptyText(stringResource(R.string.ml_classifier_dynamic_empty)) }
                } else {
                    items(state.dynamicRules, key = { "dyn_${it.domain}" }) { rule ->
                        MlDynamicRuleRow(
                            rule = rule,
                            onAllow = { viewModel.processIntent(TvMlClassifierIntent.AddException(rule.domain)) },
                            onRemove = { viewModel.processIntent(TvMlClassifierIntent.RemoveDynamicRule(rule.domain)) },
                        )
                    }
                }
            }
        }
    }
}

@OptIn(ExperimentalTvMaterial3Api::class)
@Composable
private fun MlHeader(onDismiss: () -> Unit) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        Icon(
            painter = painterResource(R.drawable.ic_ml_classifier),
            contentDescription = null,
            tint = MaterialTheme.colorScheme.primary,
            modifier = Modifier.size(28.dp),
        )
        Spacer(Modifier.width(12.dp))
        Column(Modifier.weight(1f)) {
            Text(
                text = stringResource(R.string.settings_ml_classifier_title),
                style = MaterialTheme.typography.headlineSmall,
            )
            Text(
                text = stringResource(R.string.settings_ml_classifier_desc),
                style = MaterialTheme.typography.bodySmall,
                color = TextSecondary,
            )
        }
        MlActionChip(stringResource(R.string.ml_classifier_close), onClick = onDismiss)
    }
}

@OptIn(ExperimentalTvMaterial3Api::class)
@Composable
private fun MlStatusCard(state: TvMlClassifierUiState) {
    val statusLabel = when {
        !state.enabled -> stringResource(R.string.ml_classifier_status_disabled)
        state.isPaused -> stringResource(R.string.ml_classifier_status_paused)
        else -> stringResource(R.string.ml_classifier_status_enabled)
    }
    val statusColor = when {
        !state.enabled -> TextSecondary
        state.isPaused -> Color(0xFFD97706)
        else -> NeonGreen
    }
    Column(
        modifier = Modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(10.dp))
            .background(MaterialTheme.colorScheme.surfaceVariant)
            .padding(14.dp),
    ) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) {
                Text(
                    text = stringResource(R.string.ml_classifier_hero_title),
                    style = MaterialTheme.typography.titleMedium,
                )
                Text(text = statusLabel, style = MaterialTheme.typography.labelMedium, color = statusColor)
            }
            MlStatItem(stringResource(R.string.ml_classifier_stats_evaluated), state.evaluatedCount.toString())
            Spacer(Modifier.width(24.dp))
            MlStatItem(stringResource(R.string.ml_classifier_stats_blocked), state.blockedCount.toString())
            Spacer(Modifier.width(24.dp))
            MlStatItem(
                stringResource(R.string.ml_classifier_stats_latency),
                String.format(Locale.US, "%.1f us", state.averageLatencyMicros),
            )
        }
        Spacer(Modifier.height(6.dp))
        Text(
            text = stringResource(R.string.ml_classifier_hero_desc),
            style = MaterialTheme.typography.bodySmall,
            color = TextSecondary,
        )
    }
}

@OptIn(ExperimentalTvMaterial3Api::class)
@Composable
private fun MlPauseSection(
    state: TvMlClassifierUiState,
    onIntent: (TvMlClassifierIntent) -> Unit,
) {
    Column(
        modifier = Modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(10.dp))
            .background(MaterialTheme.colorScheme.surfaceVariant)
            .padding(14.dp),
    ) {
        Text(
            text = stringResource(R.string.ml_classifier_pause_title),
            style = MaterialTheme.typography.titleMedium,
        )
        Text(
            text = stringResource(R.string.ml_classifier_pause_desc),
            style = MaterialTheme.typography.bodySmall,
            color = TextSecondary,
        )
        if (state.isPaused && state.pausedUntilMs > 0L) {
            val formatted = remember(state.pausedUntilMs) {
                DateFormat.getDateTimeInstance(DateFormat.SHORT, DateFormat.SHORT)
                    .format(Date(state.pausedUntilMs))
            }
            Spacer(Modifier.height(4.dp))
            Text(
                text = stringResource(R.string.ml_classifier_paused_until, formatted),
                style = MaterialTheme.typography.labelMedium,
                color = Color(0xFFD97706),
            )
        }
        Spacer(Modifier.height(8.dp))
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
            MlActionChip(stringResource(R.string.ml_classifier_pause_15m)) {
                onIntent(TvMlClassifierIntent.PauseFor(15))
            }
            MlActionChip(stringResource(R.string.ml_classifier_pause_1h)) {
                onIntent(TvMlClassifierIntent.PauseFor(60))
            }
            MlActionChip(stringResource(R.string.ml_classifier_pause_24h)) {
                onIntent(TvMlClassifierIntent.PauseFor(24 * 60))
            }
            if (state.isPaused) {
                MlActionChip(stringResource(R.string.ml_classifier_resume)) {
                    onIntent(TvMlClassifierIntent.Resume)
                }
            }
        }
    }
}

@OptIn(ExperimentalTvMaterial3Api::class)
@Composable
private fun MlAddExceptionForm(
    domain: String,
    onDomainChange: (String) -> Unit,
    onDone: () -> Unit,
    onSave: () -> Unit,
    onCancel: () -> Unit,
) {
    Column(
        modifier = Modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(10.dp))
            .background(MaterialTheme.colorScheme.surfaceVariant)
            .padding(12.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        Box(Modifier.fillMaxWidth()) {
            TvTextInput(
                value = domain,
                onValueChange = onDomainChange,
                placeholder = stringResource(R.string.ml_classifier_exception_hint),
                onDone = onDone,
            )
        }
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
            MlActionChip(stringResource(R.string.ml_classifier_add), onClick = onSave)
            MlActionChip(stringResource(R.string.ml_classifier_cancel), onClick = onCancel)
        }
    }
}
