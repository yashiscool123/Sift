package app.pwhs.blockads.ui.mlclassifier

import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Add
import androidx.compose.material.icons.filled.AutoAwesome
import androidx.compose.material.icons.filled.Delete
import androidx.compose.material3.FilterChip
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import app.pwhs.blockads.R
import app.pwhs.shared.ml.MlCategory
import app.pwhs.shared.ml.MlDynamicRule
import app.pwhs.blockads.ui.settings.component.SectionHeader
import app.pwhs.blockads.ui.settings.component.SettingIconBadge
import app.pwhs.blockads.ui.settings.component.SettingsCard
import app.pwhs.blockads.ui.settings.component.SettingsToggleItem
import app.pwhs.blockads.ui.theme.TextSecondary
import java.text.DateFormat
import java.util.Date
import java.util.Locale

@Composable
fun MlClassifierStatusCard(uiState: MlClassifierUiState) {
    val statusLabel = when {
        !uiState.enabled -> stringResource(R.string.ml_classifier_status_disabled)
        uiState.isPaused -> stringResource(R.string.ml_classifier_status_paused)
        else -> stringResource(R.string.ml_classifier_status_enabled)
    }
    val statusColor = when {
        !uiState.enabled -> TextSecondary
        uiState.isPaused -> Color(0xFFD97706)
        else -> Color(0xFF059669)
    }

    SettingsCard {
        Column(modifier = Modifier.padding(16.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                SettingIconBadge(
                    icon = Icons.Default.AutoAwesome,
                    tint = Color(0xFF7C3AED)
                )
                Spacer(modifier = Modifier.width(14.dp))
                Column(modifier = Modifier.weight(1f)) {
                    Text(
                        text = stringResource(R.string.ml_classifier_hero_title),
                        style = MaterialTheme.typography.titleMedium,
                        fontWeight = FontWeight.SemiBold
                    )
                    Text(
                        text = statusLabel,
                        style = MaterialTheme.typography.labelMedium,
                        color = statusColor,
                        fontWeight = FontWeight.Medium
                    )
                }
            }
            Spacer(modifier = Modifier.height(10.dp))
            Text(
                text = stringResource(R.string.ml_classifier_hero_desc),
                style = MaterialTheme.typography.bodySmall,
                color = TextSecondary
            )
            Spacer(modifier = Modifier.height(16.dp))
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween
            ) {
                StatItem(
                    label = stringResource(R.string.ml_classifier_stats_evaluated),
                    value = uiState.evaluatedCount.toString()
                )
                StatItem(
                    label = stringResource(R.string.ml_classifier_stats_blocked),
                    value = uiState.blockedCount.toString()
                )
                StatItem(
                    label = stringResource(R.string.ml_classifier_stats_latency),
                    value = String.format(Locale.US, "%.1f us", uiState.averageLatencyMicros)
                )
            }
        }
    }
}

@Composable
private fun StatItem(label: String, value: String) {
    Column(horizontalAlignment = Alignment.CenterHorizontally) {
        Text(
            text = value,
            style = MaterialTheme.typography.titleMedium,
            fontWeight = FontWeight.SemiBold
        )
        Text(
            text = label,
            style = MaterialTheme.typography.labelSmall,
            color = TextSecondary
        )
    }
}

@Composable
fun MlClassifierControlsSection(
    uiState: MlClassifierUiState,
    onIntent: (MlClassifierUiIntent) -> Unit
) {
    SectionHeader(
        title = stringResource(R.string.settings_ml_classifier_title),
        description = stringResource(R.string.settings_ml_classifier_desc)
    )
    SettingsCard {
        SettingsToggleItem(
            icon = Icons.Default.AutoAwesome,
            iconTint = Color(0xFF7C3AED),
            title = stringResource(R.string.ml_classifier_enable),
            subtitle = stringResource(R.string.ml_classifier_enable_desc),
            isChecked = uiState.enabled,
            onCheckedChange = { onIntent(MlClassifierUiIntent.SetEnabled(it)) }
        )
    }
}

@Composable
fun MlClassifierPauseSection(
    uiState: MlClassifierUiState,
    onIntent: (MlClassifierUiIntent) -> Unit
) {
    SectionHeader(title = stringResource(R.string.ml_classifier_pause_title))
    SettingsCard {
        Column(modifier = Modifier.padding(16.dp)) {
            Text(
                text = stringResource(R.string.ml_classifier_pause_desc),
                style = MaterialTheme.typography.bodySmall,
                color = TextSecondary
            )
            if (uiState.isPaused && uiState.pausedUntilMs > 0L) {
                val formatted = DateFormat.getDateTimeInstance(
                    DateFormat.SHORT,
                    DateFormat.SHORT
                ).format(Date(uiState.pausedUntilMs))
                Spacer(modifier = Modifier.height(8.dp))
                Text(
                    text = stringResource(R.string.ml_classifier_paused_until, formatted),
                    style = MaterialTheme.typography.labelMedium,
                    color = Color(0xFFD97706),
                    fontWeight = FontWeight.Medium
                )
            }
            Spacer(modifier = Modifier.height(8.dp))
            Row(
                modifier = Modifier.horizontalScroll(rememberScrollState()),
                horizontalArrangement = Arrangement.spacedBy(8.dp)
            ) {
                FilterChip(
                    selected = false,
                    onClick = { onIntent(MlClassifierUiIntent.PauseFor(15)) },
                    label = { Text(stringResource(R.string.ml_classifier_pause_15m)) }
                )
                FilterChip(
                    selected = false,
                    onClick = { onIntent(MlClassifierUiIntent.PauseFor(60)) },
                    label = { Text(stringResource(R.string.ml_classifier_pause_1h)) }
                )
                FilterChip(
                    selected = false,
                    onClick = { onIntent(MlClassifierUiIntent.PauseFor(24 * 60)) },
                    label = { Text(stringResource(R.string.ml_classifier_pause_24h)) }
                )
                if (uiState.isPaused) {
                    FilterChip(
                        selected = true,
                        onClick = { onIntent(MlClassifierUiIntent.Resume) },
                        label = { Text(stringResource(R.string.ml_classifier_resume)) }
                    )
                }
            }
        }
    }
}

@Composable
fun MlClassifierExceptionsSection(
    uiState: MlClassifierUiState,
    onAddClick: () -> Unit,
    onIntent: (MlClassifierUiIntent) -> Unit
) {
    SectionHeader(
        title = stringResource(R.string.ml_classifier_exceptions_title),
        description = stringResource(R.string.ml_classifier_exceptions_desc)
    )
    SettingsCard {
        Column {
            if (uiState.exceptions.isEmpty()) {
                Text(
                    text = stringResource(R.string.ml_classifier_exceptions_empty),
                    style = MaterialTheme.typography.bodySmall,
                    color = TextSecondary,
                    modifier = Modifier.padding(16.dp)
                )
            } else {
                uiState.exceptions.forEach { domain ->
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .padding(start = 16.dp, end = 8.dp, top = 4.dp, bottom = 4.dp),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Text(
                            text = domain,
                            style = MaterialTheme.typography.bodyMedium,
                            modifier = Modifier.weight(1f),
                            maxLines = 1,
                            overflow = TextOverflow.Ellipsis
                        )
                        IconButton(onClick = { onIntent(MlClassifierUiIntent.RemoveException(domain)) }) {
                            Icon(
                                imageVector = Icons.Default.Delete,
                                contentDescription = stringResource(R.string.ml_classifier_remove),
                                tint = TextSecondary
                            )
                        }
                    }
                }
                HorizontalDivider(color = MaterialTheme.colorScheme.outline.copy(alpha = 0.08f))
            }
            TextButton(
                onClick = onAddClick,
                modifier = Modifier.padding(horizontal = 8.dp)
            ) {
                Icon(imageVector = Icons.Default.Add, contentDescription = null)
                Spacer(modifier = Modifier.width(6.dp))
                Text(stringResource(R.string.ml_classifier_add_exception))
            }
        }
    }
}

@Composable
fun MlClassifierDynamicRulesSection(
    uiState: MlClassifierUiState,
    onIntent: (MlClassifierUiIntent) -> Unit
) {
    Row(
        modifier = Modifier.fillMaxWidth(),
        verticalAlignment = Alignment.CenterVertically
    ) {
        Column(modifier = Modifier.weight(1f)) {
            SectionHeader(
                title = stringResource(R.string.ml_classifier_dynamic_title),
                description = stringResource(R.string.ml_classifier_dynamic_desc)
            )
        }
        if (uiState.dynamicRules.isNotEmpty()) {
            TextButton(onClick = { onIntent(MlClassifierUiIntent.ClearDynamicRules) }) {
                Text(stringResource(R.string.ml_classifier_dynamic_clear))
            }
        }
    }
    SettingsCard {
        Column {
            if (uiState.dynamicRules.isEmpty()) {
                Text(
                    text = stringResource(R.string.ml_classifier_dynamic_empty),
                    style = MaterialTheme.typography.bodySmall,
                    color = TextSecondary,
                    modifier = Modifier.padding(16.dp)
                )
            } else {
                uiState.dynamicRules.forEachIndexed { index, rule ->
                    MlDynamicRuleRow(
                        rule = rule,
                        onAllow = { onIntent(MlClassifierUiIntent.AddException(rule.domain)) },
                        onRemove = { onIntent(MlClassifierUiIntent.RemoveDynamicRule(rule.domain)) }
                    )
                    if (index < uiState.dynamicRules.lastIndex) {
                        HorizontalDivider(color = MaterialTheme.colorScheme.outline.copy(alpha = 0.08f))
                    }
                }
            }
        }
    }
}

@Composable
private fun MlDynamicRuleRow(
    rule: MlDynamicRule,
    onAllow: () -> Unit,
    onRemove: () -> Unit
) {
    Row(
        modifier = Modifier
            .fillMaxWidth()
            .padding(start = 16.dp, end = 4.dp, top = 6.dp, bottom = 6.dp),
        verticalAlignment = Alignment.CenterVertically
    ) {
        Column(modifier = Modifier.weight(1f)) {
            Text(
                text = rule.domain,
                style = MaterialTheme.typography.bodyMedium,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis
            )
            Text(
                text = "${categoryLabel(rule.category)} - " +
                    stringResource(R.string.ml_classifier_dynamic_score, rule.score),
                style = MaterialTheme.typography.labelSmall,
                color = TextSecondary
            )
        }
        TextButton(onClick = onAllow) {
            Text(stringResource(R.string.ml_classifier_allow))
        }
        IconButton(onClick = onRemove) {
            Icon(
                imageVector = Icons.Default.Delete,
                contentDescription = stringResource(R.string.ml_classifier_remove),
                tint = TextSecondary
            )
        }
    }
}

@Composable
fun categoryLabel(category: MlCategory): String = stringResource(
    when (category) {
        MlCategory.ADS -> R.string.ml_category_ads
        MlCategory.TELEMETRY -> R.string.ml_category_telemetry
        MlCategory.TRACKING -> R.string.ml_category_tracking
        MlCategory.PHISHING -> R.string.ml_category_phishing
        MlCategory.DGA -> R.string.ml_category_dga
    }
)
