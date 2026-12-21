package app.pwhs.blockads.ui.trustednetworks.component

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Add
import androidx.compose.material.icons.filled.Delete
import androidx.compose.material.icons.filled.Settings
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.FilterChip
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import app.pwhs.blockads.R
import app.pwhs.blockads.data.entities.DnsProvider
import app.pwhs.blockads.service.AutoProfileRule
import app.pwhs.blockads.ui.component.LiquidGlassSwitch
import app.pwhs.blockads.ui.component.milkyGlassDialog
import app.pwhs.blockads.ui.settings.component.SettingIconBadge
import app.pwhs.blockads.ui.settings.component.SettingsCard

/** Opt-in context-aware profiles: match a Wi-Fi SSID, cellular or roaming and apply a profile. */
@Composable
fun AutoProfileSection(
    enabled: Boolean,
    rules: List<AutoProfileRule>,
    providers: List<DnsProvider>,
    currentSsid: String?,
    onToggle: (Boolean) -> Unit,
    onAddRule: (AutoProfileRule) -> Unit,
    onDeleteRule: (String) -> Unit,
    modifier: Modifier = Modifier
) {
    var showDialog by remember { mutableStateOf(false) }
    val dividerColor = MaterialTheme.colorScheme.outline.copy(alpha = 0.08f)

    Column(modifier = modifier.fillMaxWidth()) {
        SettingsCard {
            Column {
                Row(
                    modifier = Modifier
                        .fillMaxWidth()
                        .padding(horizontal = 16.dp, vertical = 14.dp),
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    SettingIconBadge(
                        icon = Icons.Default.Settings,
                        tint = Color(0xFF7C3AED)
                    )
                    Spacer(modifier = Modifier.width(14.dp))
                    Column(modifier = Modifier.weight(1f)) {
                        Text(
                            stringResource(R.string.auto_profiles_title),
                            style = MaterialTheme.typography.titleMedium,
                            fontWeight = FontWeight.SemiBold
                        )
                        Text(
                            stringResource(R.string.auto_profiles_desc),
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                    }
                    LiquidGlassSwitch(checked = enabled, onCheckedChange = onToggle)
                }
                if (enabled) {
                    HorizontalDivider(
                        modifier = Modifier.padding(horizontal = 16.dp),
                        color = dividerColor
                    )
                    rules.forEach { rule ->
                        Row(
                            modifier = Modifier
                                .fillMaxWidth()
                                .padding(start = 16.dp, end = 6.dp, top = 6.dp, bottom = 6.dp),
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            Column(modifier = Modifier.weight(1f)) {
                                Text(
                                    text = rule.summary(),
                                    style = MaterialTheme.typography.bodyMedium,
                                    fontWeight = FontWeight.Medium
                                )
                            }
                            IconButton(onClick = { onDeleteRule(rule.id) }) {
                                Icon(
                                    Icons.Default.Delete,
                                    contentDescription = stringResource(R.string.auto_profiles_delete),
                                    tint = MaterialTheme.colorScheme.error.copy(alpha = 0.8f),
                                    modifier = Modifier.size(20.dp)
                                )
                            }
                        }
                    }
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .padding(horizontal = 16.dp, vertical = 8.dp),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Icon(
                            Icons.Default.Add,
                            contentDescription = null,
                            tint = MaterialTheme.colorScheme.primary,
                            modifier = Modifier.size(20.dp)
                        )
                        Spacer(modifier = Modifier.width(10.dp))
                        TextButton(
                            onClick = { showDialog = true },
                            modifier = Modifier.weight(1f)
                        ) {
                            Text(
                                text = stringResource(R.string.auto_profiles_add),
                                modifier = Modifier.fillMaxWidth()
                            )
                        }
                    }
                }
            }
        }
    }

    if (showDialog) {
        AutoProfileDialog(
            initialSsid = currentSsid.orEmpty(),
            providers = providers,
            onDismiss = { showDialog = false },
            onAdd = { rule ->
                onAddRule(rule)
                showDialog = false
            }
        )
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun AutoProfileDialog(
    initialSsid: String,
    providers: List<DnsProvider>,
    onDismiss: () -> Unit,
    onAdd: (AutoProfileRule) -> Unit
) {
    var ssid by remember { mutableStateOf(initialSsid) }
    var routingMode by remember { mutableStateOf("") }
    var protectionLevel by remember { mutableStateOf("") }
    var dnsProviderId by remember { mutableStateOf("") }
    val routingOptions = listOf("" to "Auto", "direct" to "Direct", "wireguard" to "WireGuard", "root" to "Root", "shadowsocks" to "Proxy")
    val protectionOptions = listOf("" to "Auto", "BASIC" to "Basic", "STANDARD" to "Standard", "STRICT" to "Strict")

    AlertDialog(
        modifier = Modifier.milkyGlassDialog(),
        containerColor = Color.Transparent,
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.auto_profiles_dialog_title)) },
        text = {
            Column(modifier = Modifier.verticalScroll(rememberScrollState())) {
                OutlinedTextField(
                    value = ssid,
                    onValueChange = { ssid = it },
                    label = { Text(stringResource(R.string.auto_profiles_ssid_label)) },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )
                Spacer(modifier = Modifier.height(10.dp))
                Text(
                    stringResource(R.string.auto_profiles_routing_label),
                    style = MaterialTheme.typography.labelMedium
                )
                Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    routingOptions.forEach { (value, label) ->
                        FilterChip(
                            selected = routingMode == value,
                            onClick = { routingMode = value },
                            label = { Text(label) }
                        )
                    }
                }
                Spacer(modifier = Modifier.height(8.dp))
                Text(
                    stringResource(R.string.auto_profiles_protection_label),
                    style = MaterialTheme.typography.labelMedium
                )
                Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    protectionOptions.forEach { (value, label) ->
                        FilterChip(
                            selected = protectionLevel == value,
                            onClick = { protectionLevel = value },
                            label = { Text(label) }
                        )
                    }
                }
                Spacer(modifier = Modifier.height(8.dp))
                Text(
                    stringResource(R.string.auto_profiles_dns_label),
                    style = MaterialTheme.typography.labelMedium
                )
                FlowRow(
                    horizontalArrangement = Arrangement.spacedBy(6.dp),
                    verticalArrangement = Arrangement.spacedBy(0.dp)
                ) {
                    FilterChip(
                        selected = dnsProviderId.isEmpty(),
                        onClick = { dnsProviderId = "" },
                        label = { Text(stringResource(R.string.auto_profiles_dns_keep)) }
                    )
                    providers.forEach { provider ->
                        FilterChip(
                            selected = dnsProviderId == provider.id,
                            onClick = { dnsProviderId = provider.id },
                            label = { Text(provider.name) }
                        )
                    }
                }
            }
        },
        confirmButton = {
            TextButton(
                onClick = {
                    onAdd(
                        AutoProfileRule(
                            ssid = ssid.trim(),
                            routingMode = routingMode,
                            protectionLevel = protectionLevel,
                            dnsProviderId = dnsProviderId
                        )
                    )
                },
                enabled = ssid.isNotBlank()
            ) {
                Text(stringResource(R.string.auto_profiles_save))
            }
        },
        dismissButton = {
            TextButton(onClick = onDismiss) {
                Text(stringResource(R.string.auto_profiles_cancel))
            }
        }
    )
}
