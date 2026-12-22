package app.ys.sifttv.ui.components

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.border
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawBehind
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.graphics.lerp
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.tv.material3.ExperimentalTvMaterial3Api
import androidx.tv.material3.MaterialTheme
import app.ys.shared.ui.glass.MilkyGlassPalette
import app.ys.shared.ui.glass.milkyGlossyTextStyle
import app.ys.shared.ui.glass.rememberMilkyGlassPalette
import app.ys.shared.ui.glass.rememberMilkyGlossBrush

typealias TvMilkyGlassStyle = MilkyGlassPalette

@OptIn(ExperimentalTvMaterial3Api::class)
@Composable
fun rememberTvMilkyGlassStyle(): TvMilkyGlassStyle =
    rememberMilkyGlassPalette(MaterialTheme.colorScheme.background)

@Composable
fun rememberTvGlossTextBrush(color: Color = Color.Unspecified): Brush =
    rememberMilkyGlossBrush(rememberTvMilkyGlassStyle(), color)

@Composable
fun tvGlossyTextStyle(
    base: androidx.compose.ui.text.TextStyle,
    brush: Brush = rememberTvGlossTextBrush(),
): androidx.compose.ui.text.TextStyle = milkyGlossyTextStyle(base, rememberTvMilkyGlassStyle(), brush)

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
 * Standard milky glass surface for TV dialogs.
 */
@OptIn(ExperimentalTvMaterial3Api::class)
@Composable
fun Modifier.tvGlassDialog(
    shape: Shape = RoundedCornerShape(20.dp),
    borderHighlight: Color? = null,
): Modifier = tvGlassChrome(
    shape = shape,
    borderWidth = 1.dp,
    tintAlpha = 0.62f,
    borderHighlight = borderHighlight,
)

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
 * Power-button glass matching the phone app: neon tinted glass when tint is set, muted dark glass when null.
 */
@OptIn(ExperimentalTvMaterial3Api::class)
@Composable
fun Modifier.tvPowerGlass(
    tint: Color?,
    shape: Shape = CircleShape,
    borderWidth: Dp = 1.5.dp,
    borderHighlight: Color? = null,
): Modifier {
    val fillTop = if (tint != null) {
        lerp(tint, Color.White, 0.28f).copy(alpha = 0.86f)
    } else {
        Color(0xFF3D313A).copy(alpha = 0.96f)
    }
    val fillBottom = if (tint != null) {
        lerp(tint, Color.Black, 0.14f).copy(alpha = 0.92f)
    } else {
        Color(0xFF3A2D36).copy(alpha = 0.96f)
    }
    val rimTop = borderHighlight ?: if (tint != null) {
        lerp(tint, Color.White, 0.70f)
    } else {
        Color(0xFF66707C)
    }
    val rimBottom = borderHighlight?.copy(alpha = 0.45f) ?: if (tint != null) {
        tint.copy(alpha = 0.55f)
    } else {
        Color(0xFF59626D)
    }
    val sheenAlpha = if (tint != null) 0.32f else 0.05f
    return this
        .clip(shape)
        .drawBehind {
            val height = size.height.coerceAtLeast(1f)
            drawRect(
                brush = Brush.verticalGradient(
                    colors = listOf(fillTop, fillBottom),
                    startY = 0f,
                    endY = height,
                ),
            )
            val sheenHeight = height * 0.55f
            drawRect(
                brush = Brush.verticalGradient(
                    colors = listOf(Color.White.copy(alpha = sheenAlpha), Color.Transparent),
                    startY = 0f,
                    endY = sheenHeight,
                ),
                topLeft = Offset.Zero,
                size = Size(size.width, sheenHeight),
            )
        }
        .border(
            width = borderWidth,
            brush = Brush.verticalGradient(listOf(rimTop, rimBottom)),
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
