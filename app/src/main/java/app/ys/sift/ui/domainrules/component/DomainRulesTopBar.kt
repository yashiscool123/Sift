package app.ys.sift.ui.domainrules.component

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.width
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Add
import androidx.compose.material.icons.filled.AutoAwesome
import androidx.compose.material.icons.filled.Check
import androidx.compose.material.icons.filled.Close
import androidx.compose.material.icons.filled.Delete
import androidx.compose.material.icons.filled.FileUpload
import androidx.compose.material.icons.filled.MoreVert
import androidx.compose.material.icons.filled.Search
import androidx.compose.material.icons.filled.SelectAll
import androidx.compose.material.icons.filled.SwapVert
import androidx.compose.material.icons.outlined.Info
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import app.ys.sift.R

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun DomainRulesTopBar(
    totalRules: Int,
    selectedCount: Int,
    isReorderMode: Boolean,
    showRuleActions: Boolean,
    onClearSelection: () -> Unit,
    onSelectAll: () -> Unit,
    onBulkDelete: () -> Unit,
    onToggleReorderMode: () -> Unit,
    onOpenPresets: () -> Unit,
    onOpenTester: () -> Unit = {},
    onOpenDocs: () -> Unit,
    onOpenImport: () -> Unit,
    onAddClick: () -> Unit
) {
    val isSelectionMode = selectedCount > 0

    TopAppBar(
        navigationIcon = {
            if (isSelectionMode) {
                IconButton(onClick = onClearSelection) {
                    Icon(
                        imageVector = Icons.Default.Close,
                        contentDescription = stringResource(R.string.settings_cancel)
                    )
                }
            }
        },
        title = {
            if (isSelectionMode) {
                Text(
                    text = stringResource(R.string.rule_bulk_selected, selectedCount),
                    style = MaterialTheme.typography.titleLarge,
                    fontWeight = FontWeight.Bold
                )
            } else {
                Column {
                    Text(
                        text = stringResource(R.string.domain_rules_title),
                        style = MaterialTheme.typography.titleLarge,
                        fontWeight = FontWeight.Bold,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis
                    )
                    Text(
                        text = if (isReorderMode) {
                            stringResource(R.string.rule_reorder_mode)
                        } else {
                            pluralStringResource(R.plurals.domain_rules_count, totalRules, totalRules)
                        },
                        style = MaterialTheme.typography.labelSmall,
                        color = if (isReorderMode) {
                            MaterialTheme.colorScheme.primary
                        } else {
                            MaterialTheme.colorScheme.onSurfaceVariant
                        }
                    )
                }
            }
        },
        actions = {
            when {
                isSelectionMode -> {
                    IconButton(onClick = onSelectAll) {
                        Icon(
                            imageVector = Icons.Default.SelectAll,
                            contentDescription = "Select all"
                        )
                    }
                    IconButton(onClick = onBulkDelete) {
                        Icon(
                            imageVector = Icons.Default.Delete,
                            contentDescription = "Delete selected",
                            tint = MaterialTheme.colorScheme.error
                        )
                    }
                }
                isReorderMode -> {
                    IconButton(onClick = onToggleReorderMode) {
                        Icon(
                            imageVector = Icons.Default.Check,
                            contentDescription = "Done",
                            tint = MaterialTheme.colorScheme.primary
                        )
                    }
                }
                else -> {
                    var showMoreMenu by remember { mutableStateOf(false) }
                    IconButton(onClick = onOpenTester) {
                        Icon(
                            imageVector = Icons.Default.Search,
                            contentDescription = stringResource(R.string.rule_tester_title)
                        )
                    }
                    IconButton(onClick = onAddClick) {
                        Icon(
                            imageVector = Icons.Default.Add,
                            contentDescription = null
                        )
                    }
                    IconButton(onClick = { showMoreMenu = true }) {
                        Icon(
                            imageVector = Icons.Default.MoreVert,
                            contentDescription = null
                        )
                    }
                    DropdownMenu(
                        expanded = showMoreMenu,
                        onDismissRequest = { showMoreMenu = false }
                    ) {
                        if (showRuleActions) {
                            DropdownMenuItem(
                                leadingIcon = {
                                    Icon(
                                        imageVector = Icons.Default.AutoAwesome,
                                        contentDescription = null,
                                        tint = MaterialTheme.colorScheme.primary
                                    )
                                },
                                text = { Text(stringResource(R.string.rule_presets_title)) },
                                onClick = {
                                    showMoreMenu = false
                                    onOpenPresets()
                                }
                            )
                            DropdownMenuItem(
                                leadingIcon = {
                                    Icon(imageVector = Icons.Default.SwapVert, contentDescription = null)
                                },
                                text = { Text(stringResource(R.string.rule_reorder_mode)) },
                                onClick = {
                                    showMoreMenu = false
                                    onToggleReorderMode()
                                }
                            )
                        }
                        DropdownMenuItem(
                            leadingIcon = {
                                Icon(imageVector = Icons.Default.FileUpload, contentDescription = null)
                            },
                            text = { Text(stringResource(R.string.settings_import)) },
                            onClick = {
                                showMoreMenu = false
                                onOpenImport()
                            }
                        )
                        DropdownMenuItem(
                            leadingIcon = {
                                Icon(imageVector = Icons.Outlined.Info, contentDescription = null)
                            },
                            text = { Text(stringResource(R.string.rule_docs_action_tooltip)) },
                            onClick = {
                                showMoreMenu = false
                                onOpenDocs()
                            }
                        )
                    }
                }
            }
        },
        colors = TopAppBarDefaults.topAppBarColors(
            containerColor = MaterialTheme.colorScheme.background
        )
    )
}
