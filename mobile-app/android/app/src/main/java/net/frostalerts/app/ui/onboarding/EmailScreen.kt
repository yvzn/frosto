package net.frostalerts.app.ui.onboarding

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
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
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentType
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.LinkAnnotation
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.TextLinkStyles
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.style.TextDecoration
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import net.frostalerts.app.R
import net.frostalerts.app.ui.common.AppAlert
import net.frostalerts.app.ui.common.AppPrimaryButton
import net.frostalerts.app.ui.common.FramedScreen
import net.frostalerts.app.ui.common.errorMessage
import net.frostalerts.app.ui.theme.lead

@Composable
fun EmailScreen(viewModel: OnboardingViewModel, onCodeSent: () -> Unit, onBack: () -> Unit) {
    val state by viewModel.state.collectAsStateWithLifecycle()

    FramedScreen(
        title = stringResource(R.string.top_bar_brand),
        onBack = onBack,
        actions = {
            state.error?.let { AppAlert(errorMessage(it)) }
            // Pinned with the button: in the scrolling content, the keyboard hid it on small phones
            Column {
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    modifier = Modifier
                        .fillMaxWidth()
                        .heightIn(min = 48.dp)
                        .toggleable(value = state.consent, role = Role.Checkbox, onValueChange = viewModel::onConsentChange),
                ) {
                    Checkbox(checked = state.consent, onCheckedChange = null)
                    Text(
                        text = consentLabel(),
                        style = MaterialTheme.typography.bodyLarge,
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
            AppPrimaryButton(
                text = stringResource(R.string.email_send_code),
                onClick = { viewModel.sendCode(onCodeSent) },
                busy = state.busy,
                busyText = stringResource(R.string.sending),
            )
        },
    ) {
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
    }
}

/** "I accept the terms of use.", the terms being a link that opens the website, like its footer. */
@Composable
private fun consentLabel(): AnnotatedString {
    val link = stringResource(R.string.email_consent_link)
    val text = stringResource(R.string.email_consent, link)
    val url = stringResource(R.string.legal_url)
    val style = TextLinkStyles(SpanStyle(color = MaterialTheme.colorScheme.primary, textDecoration = TextDecoration.Underline))
    return buildAnnotatedString {
        append(text)
        linkRange(text, link)?.let { addLink(LinkAnnotation.Url(url, style), it.first, it.last + 1) }
    }
}

/**
 * Where [link] sits in [text], the sentence it was put in: the last match, since a translation may
 * repeat its words earlier. Null if a translation left it out: the label is then plain text.
 */
internal fun linkRange(text: String, link: String): IntRange? {
    if (link.isEmpty()) return null
    val start = text.lastIndexOf(link)
    return if (start < 0) null else start until start + link.length
}

/** Material checkbox without its touch target: the whole row is the touch target. */
private val CHECKBOX_SIZE = 24.dp
private val CONSENT_LABEL_GAP = 8.dp
