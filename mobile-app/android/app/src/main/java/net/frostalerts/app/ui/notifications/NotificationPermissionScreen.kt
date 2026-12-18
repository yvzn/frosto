package net.frostalerts.app.ui.notifications

import android.Manifest
import android.os.Build
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import net.frostalerts.app.R
import net.frostalerts.app.ui.common.BrandEmblem
import net.frostalerts.app.ui.common.ScreenColumn
import net.frostalerts.app.ui.theme.FrostAlertTheme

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
    ScreenColumn {
        Spacer(Modifier.height(32.dp))
        BrandEmblem(Modifier.align(Alignment.CenterHorizontally))
        Text(
            text = stringResource(R.string.notifications_title),
            style = MaterialTheme.typography.headlineMedium,
            textAlign = TextAlign.Center,
            modifier = Modifier
                .fillMaxWidth()
                .padding(top = 16.dp)
                .semantics { heading() },
        )
        Text(
            text = stringResource(R.string.notifications_body),
            style = MaterialTheme.typography.bodyLarge,
            textAlign = TextAlign.Center,
            modifier = Modifier.fillMaxWidth(),
        )
        Spacer(Modifier.height(16.dp))
        Button(onClick = onAllow, modifier = Modifier.fillMaxWidth()) {
            Text(stringResource(R.string.notifications_allow))
        }
        TextButton(onClick = onSkip, modifier = Modifier.fillMaxWidth()) {
            Text(stringResource(R.string.notifications_skip))
        }
    }
}

@Preview(showBackground = true)
@Composable
private fun NotificationPermissionPreview() {
    FrostAlertTheme { NotificationPermissionContent(onAllow = {}, onSkip = {}) }
}
