package app.pwhs.blockads.ui.vpnsettings.component

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.AltRoute
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Checkbox
import androidx.compose.material3.MaterialTheme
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
import app.pwhs.blockads.data.entities.WireGuardProfile
import app.pwhs.blockads.ui.component.milkyGlassDialog
import app.pwhs.blockads.ui.settings.component.SettingIconBadge
import app.pwhs.blockads.ui.settings.component.SettingsCard
import app.pwhs.blockads.utils.configIssue

/** Selects two or more WireGuard profiles to run concurrently, routed by AllowedIPs. */
@Composable
fun WgMultiTunnelCard(
    profiles: List<WireGuardProfile>,
    selectedIds: Set<String>,
    onSelectionChange: (Set<String>) -> Unit,
    modifier: Modifier = Modifier
) {
    var showDialog by remember { mutableStateOf(false) }
    val validProfiles = profiles.filter { it.configIssue == null }

    SettingsCard(
        modifier = modifier
            .fillMaxWidth()
            .clickable(enabled = validProfiles.size >= 2) { showDialog = true }
    ) {
        Row(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 16.dp, vertical = 14.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            SettingIconBadge(icon = Icons.AutoMirrored.Filled.AltRoute, tint = Color(0xFF7C3AED))
            Spacer(modifier = Modifier.width(14.dp))
            Column(modifier = Modifier.weight(1f)) {
                Text(
                    text = stringResource(R.string.wg_multi_tunnel_title),
                    style = MaterialTheme.typography.titleMedium,
                    fontWeight = FontWeight.SemiBold
                )
                Text(
                    text = if (selectedIds.size < 2) {
                        stringResource(R.string.wg_multi_tunnel_off)
                    } else {
                        stringResource(R.string.wg_multi_tunnel_count, selectedIds.size)
                    },
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
            }
        }
    }

    if (showDialog) {
        var draft by remember { mutableStateOf(selectedIds) }
        AlertDialog(
            modifier = Modifier.milkyGlassDialog(),
            containerColor = Color.Transparent,
            onDismissRequest = { showDialog = false },
            title = { Text(stringResource(R.string.wg_multi_tunnel_title)) },
            text = {
                LazyColumn(modifier = Modifier.heightIn(max = 360.dp)) {
                    items(validProfiles, key = { it.id }) { profile ->
                        Row(
                            modifier = Modifier
                                .fillMaxWidth()
                                .clickable {
                                    draft = if (profile.id in draft) draft - profile.id else draft + profile.id
                                }
                                .padding(vertical = 6.dp),
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            Checkbox(
                                checked = profile.id in draft,
                                onCheckedChange = { checked ->
                                    draft = if (checked) draft + profile.id else draft - profile.id
                                }
                            )
                            Spacer(modifier = Modifier.width(8.dp))
                            Text(profile.name, style = MaterialTheme.typography.bodyMedium)
                        }
                    }
                }
            },
            confirmButton = {
                TextButton(onClick = {
                    onSelectionChange(draft)
                    showDialog = false
                }) {
                    Text(stringResource(R.string.wg_scoped_apps_save))
                }
            },
            dismissButton = {
                TextButton(onClick = { showDialog = false }) {
                    Text(stringResource(R.string.auto_profiles_cancel))
                }
            }
        )
    }
}
