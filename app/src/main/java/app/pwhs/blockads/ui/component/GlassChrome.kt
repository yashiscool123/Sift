package app.pwhs.blockads.ui.component

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.runtime.Composable
import androidx.compose.runtime.Immutable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp

@Immutable
data class GlassChromeColors(
    val tintTop: Color,
    val tintBottom: Color,
    val rim: Color,
    val sheen: Color,
)

/**
 * Keeps chrome translucency in step with the user's liquid-glass preset so docked
 * navigation shares the milky glass look of the floating capsule.
 */
@Composable
fun rememberGlassChromeColors(): GlassChromeColors {
    val preset = LocalLiquidGlassPreset.current
    val milky = rememberMilkyGlassStyle()
    return remember(preset, milky) {
        val fillScale = when (preset) {
            LiquidGlassPreset.CLEAR -> 0.65f
            LiquidGlassPreset.BALANCED -> 1f
            LiquidGlassPreset.FROSTED -> 1.2f
        }
        GlassChromeColors(
            tintTop = milky.fillTop.copy(alpha = (milky.fillTop.alpha * fillScale).coerceAtMost(0.95f)),
            tintBottom = milky.fillBottom.copy(alpha = (milky.fillBottom.alpha * fillScale).coerceAtMost(0.95f)),
            rim = milky.rimBottom,
            sheen = milky.rimTop,
        )
    }
}

/**
 * Translucent tint plus a lit rim, drawn as one chrome layer over whatever sits behind it.
 */
@Composable
fun Modifier.glassChrome(
    shape: Shape,
    borderWidth: Dp = 1.dp,
    colors: GlassChromeColors = rememberGlassChromeColors(),
): Modifier = this
    .background(
        brush = Brush.verticalGradient(listOf(colors.tintTop, colors.tintBottom)),
        shape = shape,
    )
    .border(
        width = borderWidth,
        brush = Brush.verticalGradient(listOf(colors.sheen, colors.rim)),
        shape = shape,
    )
