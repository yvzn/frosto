package net.frostalerts.app.ui.onboarding

import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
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
import net.frostalerts.app.ui.common.BrandEmblem
import net.frostalerts.app.ui.common.ScreenColumn
import net.frostalerts.app.ui.theme.FrostAlertTheme

/** @param signOutReason why the user was signed out, when they did not log out themselves */
@Composable
fun WelcomeScreen(signOutReason: SignOutReason? = null, onStart: () -> Unit) {
    ScreenColumn {
        signOutReason?.let { SignedOutCard(it) }
        Spacer(Modifier.height(32.dp))
        BrandEmblem(Modifier.align(Alignment.CenterHorizontally))
        Text(
            text = stringResource(R.string.welcome_title),
            style = MaterialTheme.typography.headlineMedium,
            textAlign = TextAlign.Center,
            modifier = Modifier
                .fillMaxWidth()
                .padding(top = 16.dp)
                .semantics { heading() },
        )
        Text(
            text = stringResource(R.string.welcome_body),
            style = MaterialTheme.typography.bodyLarge,
            textAlign = TextAlign.Center,
            modifier = Modifier.fillMaxWidth(),
        )
        Spacer(Modifier.height(16.dp))
        Button(onClick = onStart, modifier = Modifier.fillMaxWidth()) {
            Text(stringResource(R.string.welcome_start))
        }
    }
}

@Composable
private fun SignedOutCard(reason: SignOutReason) {
    Card(
        colors = CardDefaults.cardColors(
            containerColor = MaterialTheme.colorScheme.secondaryContainer,
            contentColor = MaterialTheme.colorScheme.onSecondaryContainer,
        ),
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
