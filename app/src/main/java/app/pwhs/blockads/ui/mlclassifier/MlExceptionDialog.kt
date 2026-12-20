package app.pwhs.blockads.ui.mlclassifier

import androidx.compose.ui.graphics.Color
import app.pwhs.blockads.ui.component.milkyGlassDialog
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import app.pwhs.blockads.R

@Composable
fun MlExceptionDialog(
    onDismiss: () -> Unit,
    onAdd: (String) -> Unit
) {
    var domain by remember { mutableStateOf("") }

    AlertDialog(
        modifier = Modifier.milkyGlassDialog(), containerColor = Color.Transparent ,
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.ml_classifier_dialog_title)) },
        text = {
            OutlinedTextField(
                value = domain,
                onValueChange = { domain = it },
                label = { Text(stringResource(R.string.ml_classifier_exception_hint)) },
                singleLine = true,
                modifier = Modifier.fillMaxWidth(),
                shape = RoundedCornerShape(12.dp)
            )
        },
        confirmButton = {
            Button(
                onClick = { onAdd(domain) },
                enabled = domain.isNotBlank()
            ) { Text(stringResource(R.string.ml_classifier_add)) }
        },
        dismissButton = {
            TextButton(onClick = onDismiss) {
                Text(stringResource(R.string.ml_classifier_cancel))
            }
        }
    )
}
