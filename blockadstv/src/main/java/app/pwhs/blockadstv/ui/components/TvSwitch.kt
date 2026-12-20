package app.pwhs.blockadstv.ui.components

import androidx.compose.animation.core.animateDpAsState
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.unit.dp
import androidx.tv.material3.ExperimentalTvMaterial3Api
import androidx.tv.material3.MaterialTheme
import app.pwhs.blockadstv.ui.components.tvGlassButton
import app.pwhs.blockadstv.ui.components.tvGlassChrome

@OptIn(ExperimentalTvMaterial3Api::class)
@Composable
fun TvSwitch(
    checked: Boolean,
    modifier: Modifier = Modifier,
) {
    val thumbOffset by animateDpAsState(
        targetValue = if (checked) 20.dp else 0.dp,
        label = "thumb_offset",
    )

    val trackShape = RoundedCornerShape(12.dp)
    val trackModifier = if (checked) {
        Modifier.tvGlassButton(
            shape = trackShape,
            tint = MaterialTheme.colorScheme.primary,
            borderHighlight = MaterialTheme.colorScheme.primary,
        )
    } else {
        Modifier.tvGlassChrome(shape = trackShape, tintAlpha = 0.34f)
    }

    val thumbColor = if (checked) {
        MaterialTheme.colorScheme.onPrimary
    } else {
        MaterialTheme.colorScheme.onSurfaceVariant.copy(alpha = 0.6f)
    }

    Box(
        modifier = modifier
            .width(44.dp)
            .height(24.dp)
            .then(trackModifier),
        contentAlignment = Alignment.CenterStart,
    ) {
        Box(
            modifier = Modifier
                .offset(x = thumbOffset + 2.dp)
                .size(20.dp)
                .clip(CircleShape)
                .background(thumbColor),
        )
    }
}
