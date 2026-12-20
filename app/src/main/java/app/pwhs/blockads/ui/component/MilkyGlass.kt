package app.pwhs.blockads.ui.component

import androidx.compose.foundation.border
import androidx.compose.material3.AlertDialogDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawBehind
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.graphics.lerp
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import app.pwhs.shared.ui.glass.MilkyGlassPalette
import app.pwhs.shared.ui.glass.milkyGlossyTextStyle
import app.pwhs.shared.ui.glass.rememberMilkyGlassPalette
import app.pwhs.shared.ui.glass.rememberMilkyGlossBrush

typealias MilkyGlassStyle = MilkyGlassPalette

@Composable
fun rememberMilkyGlassStyle(): MilkyGlassStyle =
    rememberMilkyGlassPalette(MaterialTheme.colorScheme.background)

@Composable
fun rememberMilkyBackdropBrush(): Brush {
    val style = rememberMilkyGlassStyle()
    return remember(style) {
        Brush.verticalGradient(
            colors = listOf(style.backdropTop, style.backdropMiddle, style.backdropBottom),
        )
    }
}

@Composable
fun rememberGlossTextBrush(color: Color = Color.Unspecified): Brush =
    rememberMilkyGlossBrush(rememberMilkyGlassStyle(), color)

@Composable
fun glossyTextStyle(
    base: TextStyle,
    brush: Brush = rememberGlossTextBrush(),
): TextStyle = milkyGlossyTextStyle(base, rememberMilkyGlassStyle(), brush)

/**
 * Draws a milky glass fill, top sheen and lit rim. Content and ripple stay intact.
 * Use [soft] for tiles nested inside a glass card.
 */
@Composable
fun Modifier.milkyGlass(
    shape: Shape,
    borderWidth: Dp = 1.dp,
    soft: Boolean = false,
    sheen: Boolean = true,
    borderHighlight: Color? = null,
): Modifier {
    val style = rememberMilkyGlassStyle()
    val fillScale = if (soft) 0.55f else 1f
    val sheenScale = if (soft) 0.55f else 1f
    return this
        .clip(shape)
        .drawBehind {
            val height = size.height.coerceAtLeast(1f)
            drawRect(
                brush = Brush.verticalGradient(
                    colors = listOf(
                        style.fillTop.scaleAlpha(fillScale),
                        style.fillBottom.scaleAlpha(fillScale),
                    ),
                    startY = 0f,
                    endY = height,
                ),
            )
            if (sheen) {
                val sheenHeight = height * 0.55f
                drawRect(
                    brush = Brush.verticalGradient(
                        colors = listOf(style.sheenTop.scaleAlpha(sheenScale), Color.Transparent),
                        startY = 0f,
                        endY = sheenHeight,
                    ),
                    topLeft = Offset.Zero,
                    size = Size(size.width, sheenHeight),
                )
            }
        }
        .border(
            width = borderWidth,
            brush = Brush.verticalGradient(
                listOf(
                    borderHighlight ?: style.rimTop,
                    borderHighlight?.copy(alpha = 0.45f) ?: style.rimBottom,
                )
            ),
            shape = shape,
        )
}

/**
 * Glossy button or chip fill with a tinted top sheen and lit rim.
 */
@Composable
fun Modifier.milkyGlassButton(
    shape: Shape,
    tint: Color,
    borderWidth: Dp = 1.dp,
    borderHighlight: Color? = null,
): Modifier {
    val style = rememberMilkyGlassStyle()
    return this
        .clip(shape)
        .drawBehind {
            val height = size.height.coerceAtLeast(1f)
            drawRect(
                brush = Brush.verticalGradient(
                    colors = listOf(
                        lerp(tint, Color.White, 0.24f),
                        tint.copy(alpha = tint.alpha.coerceAtLeast(0.85f)),
                    ),
                    startY = 0f,
                    endY = height,
                ),
            )
            val sheenHeight = height * 0.55f
            drawRect(
                brush = Brush.verticalGradient(
                    colors = listOf(Color.White.copy(alpha = 0.32f), Color.Transparent),
                    startY = 0f,
                    endY = sheenHeight,
                ),
                topLeft = Offset.Zero,
                size = Size(size.width, sheenHeight),
            )
        }
        .border(
            width = borderWidth,
            brush = Brush.verticalGradient(
                listOf(
                    borderHighlight ?: style.rimTop,
                    borderHighlight?.copy(alpha = 0.45f) ?: style.rimBottom,
                )
            ),
            shape = shape,
        )
}

/**
 * Standard milky glass surface for phone dialogs.
 */
@Composable
fun Modifier.milkyGlassDialog(
    shape: Shape = AlertDialogDefaults.shape,
    borderHighlight: Color? = null,
): Modifier = milkyGlass(
    shape = shape,
    borderWidth = 1.dp,
    borderHighlight = borderHighlight,
)

private fun Color.scaleAlpha(scale: Float): Color =
    copy(alpha = (alpha * scale).coerceIn(0f, 1f))
