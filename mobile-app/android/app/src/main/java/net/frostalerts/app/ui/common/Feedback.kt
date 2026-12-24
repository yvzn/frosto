package net.frostalerts.app.ui.common

import androidx.annotation.DrawableRes
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import net.frostalerts.app.R
import net.frostalerts.app.ui.theme.frostColors

/** Bootstrap `.alert` variants: the one way the app shows a message about what just happened. */
enum class AlertKind { Danger, Info }

/**
 * Bootstrap `.alert`: icon, tinted background, thin border, 8 dp corners. Server errors go here, above
 * the button that failed; field errors stay under their field. Read out when it appears or changes.
 */
@Composable
fun AppAlert(message: String, modifier: Modifier = Modifier, kind: AlertKind = AlertKind.Danger) {
    val scheme = MaterialTheme.colorScheme
    val (container, content, border, icon) = when (kind) {
        AlertKind.Danger -> AlertColors(scheme.errorContainer, scheme.onErrorContainer, MaterialTheme.frostColors.dangerBorder, R.drawable.ic_error)
        AlertKind.Info -> AlertColors(scheme.primaryContainer, scheme.onPrimaryContainer, MaterialTheme.frostColors.infoBorder, R.drawable.ic_info)
    }
    AppCard(
        containerColor = container,
        contentColor = content,
        borderColor = border,
        modifier = modifier
            .fillMaxWidth()
            .semantics(mergeDescendants = true) { liveRegion = LiveRegionMode.Polite },
    ) {
        Row(
            horizontalArrangement = Arrangement.spacedBy(12.dp),
            modifier = Modifier.padding(16.dp),
        ) {
            Icon(painterResource(icon), contentDescription = null, modifier = Modifier.size(24.dp))
            Text(message, style = MaterialTheme.typography.bodyLarge, modifier = Modifier.weight(1f))
        }
    }
}

private data class AlertColors(val container: Color, val content: Color, val border: Color, @DrawableRes val icon: Int)

/**
 * Bootstrap `.badge`: a short status, not clickable. The icon says the same as the color,
 * so the status never depends on the color alone.
 */
@Composable
fun StatusChip(
    text: String,
    @DrawableRes icon: Int?,
    containerColor: Color,
    contentColor: Color,
    modifier: Modifier = Modifier,
) {
    Row(
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(4.dp),
        modifier = modifier
            .background(containerColor, MaterialTheme.shapes.small)
            .padding(start = if (icon != null) 6.dp else 8.dp, end = 8.dp, top = 2.dp, bottom = 2.dp),
    ) {
        if (icon != null) {
            Icon(painterResource(icon), contentDescription = null, tint = contentColor, modifier = Modifier.size(18.dp))
        }
        Text(text, style = MaterialTheme.typography.labelMedium, color = contentColor)
    }
}

/** Grey block standing for content being loaded, pulsing gently. Hidden from screen readers: the caller says "Loading". */
@Composable
fun Placeholder(
    modifier: Modifier = Modifier,
    width: Dp? = null,
    height: Dp = 16.dp,
    shape: Shape = MaterialTheme.shapes.small,
) {
    val transition = rememberInfiniteTransition(label = "placeholder")
    val alpha by transition.animateFloat(
        initialValue = 1f,
        targetValue = 0.5f,
        animationSpec = infiniteRepeatable(tween(durationMillis = 800), RepeatMode.Reverse),
        label = "placeholder alpha",
    )
    Box(
        modifier
            .then(if (width != null) Modifier.size(width, height) else Modifier.fillMaxWidth().height(height))
            .alpha(alpha)
            .background(MaterialTheme.colorScheme.surfaceContainer, shape),
    )
}
