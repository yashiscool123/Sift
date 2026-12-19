package app.pwhs.blockadstv.ui.components

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.border
import androidx.compose.foundation.shape.CircleShape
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
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.tv.material3.ExperimentalTvMaterial3Api
import androidx.tv.material3.MaterialTheme

/**
 * Milky glass palette for TV surfaces. Matches the phone and Windows themes:
 * light, dark and pure-black OLED.
 */
@Immutable
data class TvMilkyGlassStyle(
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

@OptIn(ExperimentalTvMaterial3Api::class)
@Composable
fun rememberTvMilkyGlassStyle(): TvMilkyGlassStyle {
    val background = MaterialTheme.colorScheme.background
    val isDark = background.luminance() < 0.5f
    val isOled = isDark && background.luminance() <= 0.001f
    return remember(isDark, isOled) {
        when {
            isOled -> TvMilkyGlassStyle(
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

            isDark -> TvMilkyGlassStyle(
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

            else -> TvMilkyGlassStyle(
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
fun rememberTvGlossTextBrush(color: Color = Color.Unspecified): Brush {
    val style = rememberTvMilkyGlassStyle()
    return remember(color, style) {
        if (color == Color.Unspecified) {
            Brush.verticalGradient(listOf(style.glossTop, style.glossBottom))
        } else {
            Brush.verticalGradient(listOf(lerp(color, Color.White, 0.28f), color))
        }
    }
}

@Composable
fun tvGlossyTextStyle(
    base: androidx.compose.ui.text.TextStyle,
    brush: Brush = rememberTvGlossTextBrush(),
): androidx.compose.ui.text.TextStyle = base.copy(brush = brush)

/**
 * Draws a milky glass fill, top sheen and lit rim for TV cards, buttons and nav items.
 */
@OptIn(ExperimentalTvMaterial3Api::class)
@Composable
fun Modifier.tvGlassChrome(
    shape: Shape,
    borderWidth: Dp = 1.dp,
    tintAlpha: Float = 0.34f,
    borderHighlight: Color? = null,
): Modifier {
    val style = rememberTvMilkyGlassStyle()
    val fillScale = (tintAlpha / 0.34f).coerceIn(0.7f, 1.3f)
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
            val sheenHeight = height * 0.55f
            drawRect(
                brush = Brush.verticalGradient(
                    colors = listOf(style.sheenTop, Color.Transparent),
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
 * Lighter glass for tiles nested inside a glass card.
 */
@OptIn(ExperimentalTvMaterial3Api::class)
@Composable
fun Modifier.tvSoftGlass(
    shape: Shape,
    borderWidth: Dp = 1.dp,
): Modifier {
    val style = rememberTvMilkyGlassStyle()
    return this
        .clip(shape)
        .drawBehind {
            val height = size.height.coerceAtLeast(1f)
            drawRect(
                brush = Brush.verticalGradient(
                    colors = listOf(
                        style.fillTop.scaleAlpha(0.55f),
                        style.fillBottom.scaleAlpha(0.55f),
                    ),
                    startY = 0f,
                    endY = height,
                ),
            )
        }
        .border(
            width = borderWidth,
            brush = Brush.verticalGradient(
                listOf(style.rimTop.copy(alpha = style.rimTop.alpha * 0.7f), style.rimBottom)
            ),
            shape = shape,
        )
}

/**
 * Glossy button fill with state color, top sheen and a lit rim.
 */
@Composable
fun Modifier.tvGlassButton(
    shape: Shape,
    tint: Color,
    borderWidth: Dp = 1.dp,
    borderHighlight: Color? = null,
): Modifier {
    val style = rememberTvMilkyGlassStyle()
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
 * Milky aurora backdrop shared by all TV screens behind the navigation rail and content.
 */
@Composable
fun TvMilkyBackdrop(modifier: Modifier = Modifier) {
    val style = rememberTvMilkyGlassStyle()
    val green = Color(0xFF34D399)
    val blue = Color(0xFF58A6FF)
    val violet = Color(0xFFA78BFA)
    val auroraAlpha = if (style.isDark) 0.20f else 0.12f
    Canvas(modifier = modifier) {
        drawRect(
            brush = Brush.verticalGradient(
                listOf(style.backdropTop, style.backdropMiddle, style.backdropBottom)
            )
        )
        drawCircle(
            brush = Brush.radialGradient(listOf(green.copy(alpha = auroraAlpha), Color.Transparent)),
            radius = size.minDimension * 0.75f,
            center = Offset(size.width * 0.86f, size.height * 0.05f),
        )
        drawCircle(
            brush = Brush.radialGradient(listOf(blue.copy(alpha = auroraAlpha * 0.8f), Color.Transparent)),
            radius = size.minDimension * 0.65f,
            center = Offset(size.width * 0.18f, size.height * 0.9f),
        )
        drawCircle(
            brush = Brush.radialGradient(listOf(violet.copy(alpha = auroraAlpha * 0.6f), Color.Transparent)),
            radius = size.minDimension * 0.5f,
            center = Offset(size.width * 0.55f, size.height * 0.52f),
        )
    }
}

private fun Color.scaleAlpha(scale: Float): Color =
    copy(alpha = (alpha * scale).coerceIn(0f, 1f))
