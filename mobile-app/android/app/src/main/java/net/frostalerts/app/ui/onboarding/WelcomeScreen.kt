package net.frostalerts.app.ui.onboarding

import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import net.frostalerts.app.R
import net.frostalerts.app.data.session.SignOutReason
import net.frostalerts.app.ui.common.AppCard
import net.frostalerts.app.ui.common.AppPrimaryButton
import net.frostalerts.app.ui.common.FramedScreen
import net.frostalerts.app.ui.common.Illustration
import net.frostalerts.app.ui.theme.FrostAlertTheme
import net.frostalerts.app.ui.theme.frostColors
import net.frostalerts.app.ui.theme.lead

/** @param signOutReason why the user was signed out, when they did not log out themselves */
@Composable
fun WelcomeScreen(signOutReason: SignOutReason? = null, onStart: () -> Unit) {
    FramedScreen(title = stringResource(R.string.top_bar_brand)) {
        signOutReason?.let { SignedOutCard(it) }
        // Smaller with a message above, so that "Get started" stays in view on a small phone
        Illustration(
            id = R.drawable.illustration_hero,
            maxHeight = if (signOutReason != null) 96.dp else 136.dp,
            modifier = Modifier.padding(vertical = if (signOutReason != null) 0.dp else 16.dp),
        )
        Text(
            text = stringResource(R.string.welcome_title),
            style = MaterialTheme.typography.displaySmall,
            textAlign = TextAlign.Center,
            modifier = Modifier
                .fillMaxWidth()
                .semantics { heading() },
        )
        Text(
            text = stringResource(R.string.welcome_body),
            style = MaterialTheme.typography.lead,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            textAlign = TextAlign.Center,
            modifier = Modifier.fillMaxWidth(),
        )
        Spacer(Modifier.height(8.dp))
        AppPrimaryButton(text = stringResource(R.string.welcome_start), onClick = onStart)
    }
}

/** Bootstrap `.alert-primary`. */
@Composable
private fun SignedOutCard(reason: SignOutReason) {
    AppCard(
        containerColor = MaterialTheme.colorScheme.primaryContainer,
        contentColor = MaterialTheme.colorScheme.onPrimaryContainer,
        borderColor = MaterialTheme.frostColors.infoBorder,
        modifier = Modifier
            .fillMaxWidth()
            .semantics { liveRegion = LiveRegionMode.Polite },
    ) {
        Text(
            text = stringResource(
                when (reason) {
                    SignOutReason.SessionRejected -> R.string.signed_out_rejected
                    SignOutReason.AccountDeleted -> R.string.signed_out_account_deleted
                },
            ),
            style = MaterialTheme.typography.bodyLarge,
            modifier = Modifier.padding(16.dp),
        )
    }
}

@Preview(showBackground = true)
@Composable
private fun WelcomePreview() {
    FrostAlertTheme { WelcomeScreen(onStart = {}) }
}

@Preview(showBackground = true)
@Composable
private fun WelcomeAfterDeletionPreview() {
    FrostAlertTheme { WelcomeScreen(signOutReason = SignOutReason.AccountDeleted, onStart = {}) }
}
