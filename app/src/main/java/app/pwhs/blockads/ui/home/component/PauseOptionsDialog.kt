package app.pwhs.blockads.ui.home.component

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import app.pwhs.blockads.R
import app.pwhs.blockads.service.PauseController

/** Lets the user pick how long protection stays paused, or until Wi-Fi changes. */
@Composable
fun PauseOptionsDialog(
    onDismiss: () -> Unit,
    onSelect: (durationMs: Long, untilWifiChange: Boolean) -> Unit,
) {
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.home_pause_dialog_title)) },
        text = {
            Column(modifier = Modifier.fillMaxWidth()) {
                PauseOption(stringResource(R.string.home_pause_15m)) {
                    onSelect(PauseController.DURATION_15_MIN, false)
                }
                PauseOption(stringResource(R.string.home_pause_30m)) {
                    onSelect(PauseController.DURATION_30_MIN, false)
                }
                PauseOption(stringResource(R.string.home_pause_1h)) {
                    onSelect(PauseController.DURATION_1_HOUR, false)
                }
                PauseOption(stringResource(R.string.home_pause_4h)) {
                    onSelect(PauseController.DURATION_4_HOURS, false)
                }
                PauseOption(stringResource(R.string.home_pause_until_wifi)) {
                    onSelect(0L, true)
                }
            }
        },
        confirmButton = {
            TextButton(onClick = onDismiss) {
                Text(stringResource(R.string.settings_cancel))
            }
        },
    )
}

@Composable
private fun PauseOption(label: String, onClick: () -> Unit) {
    TextButton(
        onClick = onClick,
        modifier = Modifier
            .fillMaxWidth()
            .padding(vertical = 2.dp),
    ) {
        Text(
            text = label,
            style = MaterialTheme.typography.bodyLarge,
            modifier = Modifier.fillMaxWidth(),
        )
    }
}
