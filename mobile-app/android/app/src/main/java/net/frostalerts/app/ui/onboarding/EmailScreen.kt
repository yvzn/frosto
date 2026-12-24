package net.frostalerts.app.ui.onboarding

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.Checkbox
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.autofill.ContentType
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentType
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import net.frostalerts.app.R
import net.frostalerts.app.ui.common.AppAlert
import net.frostalerts.app.ui.common.AppLinkButton
import net.frostalerts.app.ui.common.AppPrimaryButton
import net.frostalerts.app.ui.common.FramedScreen
import net.frostalerts.app.ui.common.errorMessage
import net.frostalerts.app.ui.theme.lead

@Composable
fun EmailScreen(viewModel: OnboardingViewModel, onCodeSent: () -> Unit, onBack: () -> Unit) {
    val state by viewModel.state.collectAsStateWithLifecycle()
    val uriHandler = LocalUriHandler.current
    val legalUrl = stringResource(R.string.legal_url)

    FramedScreen(title = stringResource(R.string.top_bar_brand), onBack = onBack) {
        Text(
            text = stringResource(R.string.email_title),
            style = MaterialTheme.typography.headlineMedium,
            modifier = Modifier.semantics { heading() },
        )
        Text(
            text = stringResource(R.string.email_body),
            style = MaterialTheme.typography.lead,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
        )

        OutlinedTextField(
            value = state.email,
            onValueChange = viewModel::onEmailChange,
            label = { Text(stringResource(R.string.email_label)) },
            singleLine = true,
            isError = state.emailInvalid,
            supportingText = if (state.emailInvalid) {
                { Text(stringResource(R.string.email_invalid)) }
            } else null,
            keyboardOptions = KeyboardOptions(
                keyboardType = KeyboardType.Email,
                imeAction = ImeAction.Done,
                autoCorrectEnabled = false,
            ),
            keyboardActions = KeyboardActions(onDone = { viewModel.sendCode(onCodeSent) }),
            modifier = Modifier
                .fillMaxWidth()
                .semantics { contentType = ContentType.EmailAddress },
        )

        Column {
            Row(
                verticalAlignment = Alignment.CenterVertically,
                modifier = Modifier
                    .fillMaxWidth()
                    .toggleable(value = state.consent, role = Role.Checkbox, onValueChange = viewModel::onConsentChange),
            ) {
                Checkbox(checked = state.consent, onCheckedChange = null)
                Text(
                    text = stringResource(R.string.email_consent),
                    style = MaterialTheme.typography.bodyMedium,
                    modifier = Modifier.padding(start = CONSENT_LABEL_GAP),
                )
            }
            // Under the label of its checkbox, like the field error under its field
            if (state.consentMissing) {
                Text(
                    text = stringResource(R.string.email_consent_required),
                    color = MaterialTheme.colorScheme.error,
                    style = MaterialTheme.typography.bodySmall,
                    modifier = Modifier.padding(start = CHECKBOX_SIZE + CONSENT_LABEL_GAP, top = 4.dp),
                )
            }
        }
        AppLinkButton(text = stringResource(R.string.email_legal_link), onClick = { uriHandler.openUri(legalUrl) })

        state.error?.let { AppAlert(errorMessage(it)) }

        AppPrimaryButton(
            text = stringResource(R.string.email_send_code),
            onClick = { viewModel.sendCode(onCodeSent) },
            busy = state.busy,
            busyText = stringResource(R.string.sending),
        )
    }
}

/** Material checkbox without its touch target: the whole row is the touch target. */
private val CHECKBOX_SIZE = 24.dp
private val CONSENT_LABEL_GAP = 8.dp
