package app.pwhs.blockads.ui.settings.component

import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp
import app.pwhs.blockads.ui.component.dpadFocusRing
import app.pwhs.blockads.ui.component.milkyGlass

@Composable
fun SettingsCard(
    modifier: Modifier = Modifier,
    onClick: (() -> Unit)? = null,
    content: @Composable () -> Unit
) {
    val cardColors = CardDefaults.cardColors(containerColor = Color.Transparent)
    val cardShape = RoundedCornerShape(16.dp)

    if (onClick != null) {
        Card(
            onClick = onClick,
            colors = cardColors,
            shape = cardShape,
            modifier = modifier.milkyGlass(cardShape).dpadFocusRing(cardShape)
        ) {
            content()
        }
    } else {
        Card(
            colors = cardColors,
            shape = cardShape,
            modifier = modifier.milkyGlass(cardShape)
        ) {
            content()
        }
    }
}
