package app.pwhs.blockads.ui.component

import androidx.compose.foundation.border
import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.Immutable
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
import androidx.compose.ui.graphics.luminance
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp

/**
 * Milky glass palette shared by cards, buttons and labels.
 * Matches the Windows themes: light, dark and pure-black OLED.
 */
@Immutable
data class MilkyGlassStyle(
    val isDark: Boolean,
    val fillTop: Color,
    val fillBottom: Color,
    val rimTop: Color,
    val rimBottom: Color,
    val sheenTop: Color,
    val glossTop: Color,
    val glossBottom: Color,
    val backdropTop: Color,
    val backdropMiddle: Color,
    val backdropBottom: Color,
)

@Composable
fun rememberMilkyGlassStyle(): MilkyGlassStyle {
    val background = MaterialTheme.colorScheme.background
    val isDark = background.luminance() < 0.5f
    val isOled = isDark && background.luminance() <= 0.001f
    return remember(isDark, isOled) {
        when {
            isOled -> MilkyGlassStyle(
                isDark = true,
                fillTop = Color(0xB314171C),
                fillBottom = Color(0x80050508),
                rimTop = Color(0x59FFFFFF),
                rimBottom = Color(0x2EFFFFFF),
                sheenTop = Color(0x3DFFFFFF),
                glossTop = Color(0xFFFFFFFF),
                glossBottom = Color(0xFFCFE3FA),
                backdropTop = Color(0xFF000000),
                backdropMiddle = Color(0xFF04080D),
                backdropBottom = Color(0xFF020306),
            )

            isDark -> MilkyGlassStyle(
                isDark = true,
                fillTop = Color(0xB8253040),
                fillBottom = Color(0x80121925),
                rimTop = Color(0x66FFFFFF),
                rimBottom = Color(0x33FFFFFF),
                sheenTop = Color(0x3DFFFFFF),
                glossTop = Color(0xFFFFFFFF),
                glossBottom = Color(0xFFB8D4F2),
                backdropTop = Color(0xFF071310),
                backdropMiddle = Color(0xFF0A1720),
                backdropBottom = Color(0xFF0B1018),
            )

            else -> MilkyGlassStyle(
                isDark = false,
                fillTop = Color(0xEAFFFFFF),
                fillBottom = Color(0xB8FFFFFF),
                rimTop = Color(0xE6FFFFFF),
                rimBottom = Color(0xB3FFFFFF),
                sheenTop = Color(0x66FFFFFF),
                glossTop = Color(0xFF0F172A),
                glossBottom = Color(0xFF475569),
                backdropTop = Color(0xFFF4F8FB),
                backdropMiddle = Color(0xFFE9F5EF),
                backdropBottom = Color(0xFFE8F1FC),
            )
        }
    }
}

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
fun rememberGlossTextBrush(color: Color = Color.Unspecified): Brush {
    val style = rememberMilkyGlassStyle()
    return remember(color, style) {
        if (color == Color.Unspecified) {
            Brush.verticalGradient(listOf(style.glossTop, style.glossBottom))
        } else {
            Brush.verticalGradient(
                listOf(lerp(color, Color.White, 0.28f), color)
            )
        }
    }
}

@Composable
fun glossyTextStyle(
    base: TextStyle,
    brush: Brush = rememberGlossTextBrush(),
): TextStyle = base.copy(brush = brush)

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
            brush = Brush.verticalGradient(listOf(style.rimTop, style.rimBottom)),
            shape = shape,
        )
}

private fun Color.scaleAlpha(scale: Float): Color =
    copy(alpha = (alpha * scale).coerceIn(0f, 1f))
