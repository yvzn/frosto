package net.frostalerts.app.ui.notifications

import android.Manifest
import android.os.Build
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import net.frostalerts.app.R
import net.frostalerts.app.ui.common.AppLinkButton
import net.frostalerts.app.ui.common.AppPrimaryButton
import net.frostalerts.app.ui.common.FramedScreen
import net.frostalerts.app.ui.common.Illustration
import net.frostalerts.app.ui.theme.FrostAlertTheme
import net.frostalerts.app.ui.theme.lead

/**
 * Explains why before the system prompt, which Android stops showing once refused (spec 6.2, screen 4).
 *
 * @param onDone whatever the answer: the locations screen has a banner when notifications are disabled
 */
@Composable
fun NotificationPermissionScreen(onDone: () -> Unit) {
    val prompt = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { onDone() }
    NotificationPermissionContent(
        onAllow = {
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                prompt.launch(Manifest.permission.POST_NOTIFICATIONS)
            } else {
                onDone()
            }
        },
        onSkip = onDone,
    )
}

@Composable
private fun NotificationPermissionContent(onAllow: () -> Unit, onSkip: () -> Unit) {
    FramedScreen(title = stringResource(R.string.top_bar_brand)) {
        // Smaller than elsewhere: "Not now" must stay in view, in French too, on a small phone
        Illustration(R.drawable.illustration_preferences, maxHeight = 104.dp)
        Text(
            text = stringResource(R.string.notifications_title),
            style = MaterialTheme.typography.headlineMedium,
            textAlign = TextAlign.Center,
            modifier = Modifier
                .fillMaxWidth()
                .semantics { heading() },
        )
        Text(
            text = stringResource(R.string.notifications_body),
            style = MaterialTheme.typography.lead,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            textAlign = TextAlign.Center,
            modifier = Modifier.fillMaxWidth(),
        )
        AppPrimaryButton(text = stringResource(R.string.notifications_allow), onClick = onAllow)
        AppLinkButton(text = stringResource(R.string.notifications_skip), onClick = onSkip, modifier = Modifier.fillMaxWidth())
    }
}

@Preview(showBackground = true)
@Composable
private fun NotificationPermissionPreview() {
    FrostAlertTheme { NotificationPermissionContent(onAllow = {}, onSkip = {}) }
}
