package net.frostalerts.app.ui.update

import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.net.Uri
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.tooling.preview.Preview
import net.frostalerts.app.BuildConfig
import net.frostalerts.app.R
import net.frostalerts.app.ui.common.AppPrimaryButton
import net.frostalerts.app.ui.common.FramedScreen
import net.frostalerts.app.ui.common.Illustration
import net.frostalerts.app.ui.theme.FrostAlertTheme
import net.frostalerts.app.ui.theme.lead

/**
 * The server refused this version of the app (`410`, spec 4.7): nothing else can work, so there is
 * no "Try again", only the way to Google Play.
 */
@Composable
fun UpdateRequiredScreen() {
    val context = LocalContext.current
    FramedScreen(
        title = stringResource(R.string.top_bar_brand),
        centered = true,
        actions = { AppPrimaryButton(text = stringResource(R.string.update_button), onClick = { openStoreListing(context) }) },
    ) {
        Illustration(R.drawable.illustration_preferences)
        Text(
            text = stringResource(R.string.update_title),
            style = MaterialTheme.typography.headlineMedium,
            textAlign = TextAlign.Center,
            modifier = Modifier
                .fillMaxWidth()
                .semantics { heading() },
        )
        Text(
            text = stringResource(R.string.error_outdated),
            style = MaterialTheme.typography.lead,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            textAlign = TextAlign.Center,
            modifier = Modifier.fillMaxWidth(),
        )
    }
}

/** The Play Store app if there is one, else its website. */
private fun openStoreListing(context: Context) {
    val id = BuildConfig.STORE_PACKAGE
    try {
        context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("market://details?id=$id")))
    } catch (_: ActivityNotFoundException) {
        context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("https://play.google.com/store/apps/details?id=$id")))
    }
}

@Preview(showBackground = true)
@Composable
private fun UpdateRequiredPreview() {
    FrostAlertTheme { UpdateRequiredScreen() }
}
