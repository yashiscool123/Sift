package app.pwhs.blockads.ui.component

import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.graphics.painter.Painter
import androidx.compose.ui.platform.LocalContext
import androidx.core.content.ContextCompat
import app.pwhs.blockads.R
import com.google.accompanist.drawablepainter.rememberDrawablePainter

@Composable
fun rememberAppLogoPainter(): Painter {
    val context = LocalContext.current
    val drawable = remember(context) {
        ContextCompat.getDrawable(context, R.mipmap.ic_launcher_round)
    }
    return rememberDrawablePainter(drawable = drawable)
}
