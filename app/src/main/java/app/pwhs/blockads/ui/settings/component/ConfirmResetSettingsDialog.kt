package app.pwhs.blockads.ui.settings.component

import androidx.compose.ui.graphics.Color
import app.pwhs.blockads.ui.component.milkyGlassButton
import app.pwhs.blockads.ui.component.milkyGlassDialog
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import app.pwhs.blockads.R
import app.pwhs.blockads.ui.theme.BlockadsTheme
import app.pwhs.blockads.ui.theme.DangerRed

@Composable
fun ConfirmResetSettingsDialog(
    modifier: Modifier = Modifier,
    onReset: () -> Unit,
    onDismiss: () -> Unit
) {
    AlertDialog(
        modifier = modifier.milkyGlassDialog(), containerColor = Color.Transparent ,
        onDismissRequest = onDismiss,
        title = {
            Text(
                stringResource(R.string.settings_reset),
                style = app.pwhs.blockads.ui.component.glossyTextStyle(MaterialTheme.typography.titleMedium),
            )
        },
        text = { Text(stringResource(R.string.settings_reset_confirm_message)) },
        confirmButton = {
            TextButton(
                onClick = onReset,
                modifier = Modifier.milkyGlassButton(
                    RoundedCornerShape(10.dp),
                    DangerRed,
                ),
            ) {
                Text(
                    stringResource(R.string.settings_reset),
                    color = DangerRed
                )
            }
        },
        dismissButton = {
            TextButton(
                onClick = onDismiss,
                modifier = Modifier.milkyGlassButton(
                    RoundedCornerShape(10.dp),
                    MaterialTheme.colorScheme.surfaceVariant,
                ),
            ) {
                Text(stringResource(R.string.settings_cancel))
            }
        }
    )
}

@Preview(name = "Light Mode")
@Composable
private fun ConfirmResetSettingsDialogPreview() {
    BlockadsTheme {
        ConfirmResetSettingsDialog(
            onReset = {},
            onDismiss = {}
        )
    }
}
