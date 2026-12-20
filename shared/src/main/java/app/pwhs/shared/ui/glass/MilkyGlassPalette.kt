package app.pwhs.shared.ui.glass

import androidx.compose.runtime.Composable
import androidx.compose.runtime.Immutable
import androidx.compose.runtime.remember
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.lerp
import androidx.compose.ui.graphics.luminance
import androidx.compose.ui.text.TextStyle

/**
 * Milky glass palette shared by phone and TV: light, dark and pure-black OLED.
 */
@Immutable
data class MilkyGlassPalette(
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

fun milkyGlassPalette(background: Color): MilkyGlassPalette {
    val isDark = background.luminance() < 0.5f
    val isOled = isDark && background.luminance() <= 0.001f
    return when {
        isOled -> MilkyGlassPalette(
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

        isDark -> MilkyGlassPalette(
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

        else -> MilkyGlassPalette(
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

@Composable
fun rememberMilkyGlassPalette(background: Color): MilkyGlassPalette =
    remember(background) { milkyGlassPalette(background) }

@Composable
fun rememberMilkyGlossBrush(
    palette: MilkyGlassPalette,
    color: Color = Color.Unspecified,
): Brush = remember(palette, color) {
    if (color == Color.Unspecified) {
        Brush.verticalGradient(listOf(palette.glossTop, palette.glossBottom))
    } else {
        Brush.verticalGradient(listOf(lerp(color, Color.White, 0.28f), color))
    }
}

@Composable
fun milkyGlossyTextStyle(
    base: TextStyle,
    palette: MilkyGlassPalette,
    brush: Brush = rememberMilkyGlossBrush(palette),
): TextStyle = base.copy(brush = brush)
