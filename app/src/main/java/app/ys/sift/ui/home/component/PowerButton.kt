package app.ys.sift.ui.home.component

import androidx.compose.animation.animateColorAsState
import androidx.compose.animation.core.FastOutSlowInEasing
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsFocusedAsState
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.PowerSettingsNew
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawBehind
import androidx.compose.ui.draw.shadow
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.graphics.lerp
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.role
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.unit.dp
import app.ys.sift.R
import app.ys.sift.ui.theme.NeonGreen
import app.ys.sift.ui.theme.NeonYellow
import app.ys.sift.ui.theme.SecurityOrange
import app.ys.sift.ui.theme.TextSecondary

private val IdleFillTop = Color(0xFF3D313A)
private val IdleFillBottom = Color(0xFF3A2D36)
private val IdleRimTop = Color(0xFF66707C)
private val IdleRimBottom = Color(0xFF59626D)
private val NeonIcon = Color(0xFF0B1117)

@Composable
fun PowerButton(
    isActive: Boolean,
    isConnecting: Boolean,
    isStopping: Boolean = false,
    onClick: () -> Unit,
    modifier: Modifier = Modifier
) {
    val isBusy = isConnecting || isStopping
    val isIdle = !isActive && !isBusy
    val vpnStateDescription = when {
        isStopping -> stringResource(R.string.status_disconnecting)
        isConnecting -> stringResource(R.string.accessibility_vpn_connecting)
        isActive -> stringResource(R.string.accessibility_vpn_active)
        else -> stringResource(R.string.accessibility_vpn_inactive)
    }
    val toggleDescription = stringResource(R.string.accessibility_toggle_vpn)

    val accentColor by animateColorAsState(
        targetValue = when {
            isStopping -> SecurityOrange
            isConnecting -> NeonYellow
            isActive -> NeonGreen
            else -> IdleRimTop
        },
        animationSpec = tween(500),
        label = "accentColor"
    )

    val fillTop by animateColorAsState(
        targetValue = when {
            isStopping -> lerp(SecurityOrange, Color.White, 0.28f).copy(alpha = 0.86f)
            isConnecting -> lerp(NeonYellow, Color.White, 0.28f).copy(alpha = 0.86f)
            isActive -> lerp(NeonGreen, Color.White, 0.28f).copy(alpha = 0.86f)
            else -> IdleFillTop.copy(alpha = 0.96f)
        },
        animationSpec = tween(500),
        label = "fillTop"
    )

    val fillBottom by animateColorAsState(
        targetValue = when {
            isStopping -> lerp(SecurityOrange, Color.Black, 0.12f).copy(alpha = 0.92f)
            isConnecting -> lerp(NeonYellow, Color.Black, 0.14f).copy(alpha = 0.92f)
            isActive -> lerp(NeonGreen, Color.Black, 0.14f).copy(alpha = 0.92f)
            else -> IdleFillBottom.copy(alpha = 0.96f)
        },
        animationSpec = tween(500),
        label = "fillBottom"
    )

    val rimTop by animateColorAsState(
        targetValue = when {
            isStopping -> lerp(SecurityOrange, Color.White, 0.70f)
            isConnecting -> lerp(NeonYellow, Color.White, 0.70f)
            isActive -> lerp(NeonGreen, Color.White, 0.70f)
            else -> IdleRimTop
        },
        animationSpec = tween(500),
        label = "rimTop"
    )

    val rimBottom by animateColorAsState(
        targetValue = when {
            isStopping -> SecurityOrange.copy(alpha = 0.55f)
            isConnecting -> NeonYellow.copy(alpha = 0.55f)
            isActive -> NeonGreen.copy(alpha = 0.55f)
            else -> IdleRimBottom
        },
        animationSpec = tween(500),
        label = "rimBottom"
    )

    val contentColor by animateColorAsState(
        targetValue = if (isIdle) TextSecondary else NeonIcon,
        animationSpec = tween(500),
        label = "contentColor"
    )

    val scale by animateFloatAsState(
        targetValue = if (isActive || isBusy) 1f else 0.95f,
        animationSpec = tween(300),
        label = "scale"
    )

    val glowAlpha by animateFloatAsState(
        targetValue = when {
            isBusy -> 0.34f
            isActive -> 0.46f
            else -> 0f
        },
        animationSpec = tween(500),
        label = "glow"
    )

    val sheenAlpha by animateFloatAsState(
        targetValue = if (isIdle) 0.05f else 0.32f,
        animationSpec = tween(500),
        label = "sheen"
    )

    // Pulsing animation when active
    val infiniteTransition = rememberInfiniteTransition(label = "pulse")
    val pulseScale by infiniteTransition.animateFloat(
        initialValue = 1f,
        targetValue = if (isActive && !isBusy) 1.08f else 1f,
        animationSpec = infiniteRepeatable(
            animation = tween(1500, easing = FastOutSlowInEasing),
            repeatMode = RepeatMode.Reverse
        ),
        label = "pulseScale"
    )

    // Track focus so the button is visibly highlighted when navigated to
    // with a D-pad/remote (Android TV) or keyboard — without this, focus
    // lands on the button but nothing on screen indicates it (#158).
    val interactionSource = remember { MutableInteractionSource() }
    val isFocused by interactionSource.collectIsFocusedAsState()

    Box(
        contentAlignment = Alignment.Center,
        modifier = modifier.size(180.dp)
    ) {
        // Outer neon glow ring
        Box(
            modifier = Modifier
                .size(180.dp)
                .graphicsLayer { scaleX = pulseScale; scaleY = pulseScale }
                .clip(CircleShape)
                .background(
                    Brush.radialGradient(
                        colors = listOf(
                            accentColor.copy(alpha = glowAlpha),
                            Color.Transparent
                        )
                    )
                )
        )

        // Focus ring (visible only while focused via D-pad/keyboard)
        if (isFocused) {
            Box(
                modifier = Modifier
                    .size(158.dp)
                    .border(
                        width = 3.dp,
                        color = MaterialTheme.colorScheme.onBackground,
                        shape = CircleShape
                    )
            )
        }

        // Main glass button
        Box(
            contentAlignment = Alignment.Center,
            modifier = Modifier
                .size(140.dp)
                .graphicsLayer { scaleX = scale; scaleY = scale }
                .shadow(
                    elevation = if (isActive || isBusy) 20.dp else 0.dp,
                    shape = CircleShape,
                    ambientColor = accentColor.copy(alpha = 0.35f),
                    spotColor = accentColor.copy(alpha = 0.35f)
                )
                .clip(CircleShape)
                .background(
                    Brush.verticalGradient(
                        colors = listOf(fillTop, fillBottom)
                    )
                )
                .drawBehind {
                    val sheenHeight = size.height * 0.55f
                    drawRect(
                        brush = Brush.verticalGradient(
                            colors = listOf(Color.White.copy(alpha = sheenAlpha), Color.Transparent),
                            startY = 0f,
                            endY = sheenHeight
                        ),
                        topLeft = Offset.Zero,
                        size = Size(size.width, sheenHeight)
                    )
                }
                .border(
                    width = 1.5.dp,
                    brush = Brush.verticalGradient(
                        colors = listOf(rimTop, rimBottom)
                    ),
                    shape = CircleShape
                )
                .clickable(
                    interactionSource = interactionSource,
                    indication = null,
                    enabled = !isBusy
                ) { onClick() }
                .semantics {
                    contentDescription = toggleDescription
                    stateDescription = vpnStateDescription
                    role = Role.Button
                }
        ) {
            if (isBusy) {
                CircularProgressIndicator(
                    color = contentColor,
                    modifier = Modifier.size(56.dp),
                    strokeWidth = 3.dp
                )
            } else {
                Icon(
                    imageVector = Icons.Default.PowerSettingsNew,
                    contentDescription = null,
                    tint = contentColor,
                    modifier = Modifier.size(64.dp)
                )
            }
        }
    }
}
