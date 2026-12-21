package net.frostalerts.app.ui.onboarding

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import androidx.compose.ui.autofill.ContentType
import androidx.compose.ui.input.key.KeyEventType
import androidx.compose.ui.input.key.onPreviewKeyEvent
import androidx.compose.ui.input.key.type
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentType
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.TextFieldValue
import androidx.compose.ui.text.style.TextAlign
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import net.frostalerts.app.R
import net.frostalerts.app.data.api.ApiError
import net.frostalerts.app.data.isWellFormedCode
import net.frostalerts.app.data.numpadDigit
import net.frostalerts.app.ui.common.AlertKind
import net.frostalerts.app.ui.common.AppAlert
import net.frostalerts.app.ui.common.AppLinkButton
import net.frostalerts.app.ui.common.AppPrimaryButton
import net.frostalerts.app.ui.common.FramedScreen
import net.frostalerts.app.ui.common.Illustration
import net.frostalerts.app.ui.common.errorMessage
import net.frostalerts.app.ui.theme.lead

@Composable
fun CodeScreen(viewModel: OnboardingViewModel, onChangeEmail: () -> Unit, onBack: () -> Unit) {
    val state by viewModel.state.collectAsStateWithLifecycle()

    // Autofill or paste of the 6 digits confirms right away
    LaunchedEffect(state.code) {
        if (isWellFormedCode(state.code) && !state.codeInvalid) viewModel.verify()
    }

    if (state.error == ApiError.DeletionPending) {
        DeletionPendingContent(onChangeEmail)
        return
    }

    FramedScreen(
        title = stringResource(R.string.top_bar_brand),
        onBack = onBack,
        actions = {
            // One message at a time: each attempt clears the previous one
            state.error?.let { AppAlert(errorMessage(it)) }
            if (state.resent) AppAlert(stringResource(R.string.code_resent), kind = AlertKind.Info)
            AppPrimaryButton(
                text = stringResource(R.string.code_verify),
                onClick = viewModel::verify,
                enabled = !state.busy,
                busy = state.busy && !state.resending,
                busyText = stringResource(R.string.code_verifying),
            )
        },
    ) {
        Text(
            text = stringResource(R.string.code_title),
            style = MaterialTheme.typography.headlineMedium,
            modifier = Modifier.semantics { heading() },
        )
        Text(
            text = stringResource(R.string.code_body, state.sentTo),
            style = MaterialTheme.typography.lead,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
        )

        OutlinedTextField(
            // Cursor always at the end: the code is typed or pasted in one go, never edited in the middle
            value = TextFieldValue(state.code, selection = TextRange(state.code.length)),
            onValueChange = { viewModel.onCodeChange(it.text) },
            label = { Text(stringResource(R.string.code_label)) },
            singleLine = true,
            isError = state.codeInvalid,
            supportingText = if (state.codeInvalid) {
                { Text(stringResource(R.string.code_invalid)) }
            } else null,
            textStyle = MaterialTheme.typography.headlineSmall,
            keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.NumberPassword, imeAction = ImeAction.Done),
            keyboardActions = KeyboardActions(onDone = { viewModel.verify() }),
            modifier = Modifier
                .fillMaxWidth()
                .onPreviewKeyEvent { event ->
                    // Keypad digits without NumLock would be ignored by the text field
                    val digit = numpadDigit(event.nativeKeyEvent.keyCode) ?: return@onPreviewKeyEvent false
                    if (event.type == KeyEventType.KeyDown) viewModel.appendCodeDigit(digit)
                    true
                }
                .semantics { contentType = ContentType.SmsOtpCode },
        )

        Text(
            text = stringResource(R.string.code_help),
            style = MaterialTheme.typography.bodyLarge,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
        )

        Column(horizontalAlignment = Alignment.CenterHorizontally, modifier = Modifier.fillMaxWidth()) {
            if (state.resendSeconds > 0) {
                // Plain text while waiting: a faded link was easy to miss
                Box(Modifier.heightIn(min = 48.dp), contentAlignment = Alignment.Center) {
                    Text(
                        text = stringResource(R.string.code_resend_in, state.resendSeconds),
                        style = MaterialTheme.typography.bodyLarge,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                        textAlign = TextAlign.Center,
                    )
                }
            } else {
                AppLinkButton(
                    text = stringResource(R.string.code_resend),
                    onClick = viewModel::resendCode,
                    enabled = !state.busy,
                )
            }
            AppLinkButton(text = stringResource(R.string.code_change_email), onClick = onChangeEmail)
        }
    }
}

/** Sign-in refused because the account deletion is still being processed (spec 3.6). */
@Composable
private fun DeletionPendingContent(onChangeEmail: () -> Unit) {
    // System back too: otherwise the error would stay and show as a generic one on the email screen
    BackHandler(onBack = onChangeEmail)
    FramedScreen(
        title = stringResource(R.string.top_bar_brand),
        onBack = onChangeEmail,
        centered = true,
        actions = { AppPrimaryButton(text = stringResource(R.string.deletion_pending_back), onClick = onChangeEmail) },
    ) {
        Illustration(R.drawable.illustration_help)
        Text(
            text = stringResource(R.string.deletion_pending_title),
            style = MaterialTheme.typography.headlineMedium,
            textAlign = TextAlign.Center,
            modifier = Modifier
                .fillMaxWidth()
                .semantics { heading() },
        )
        Text(
            text = stringResource(R.string.deletion_pending_body),
            style = MaterialTheme.typography.lead,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            textAlign = TextAlign.Center,
            modifier = Modifier.fillMaxWidth(),
        )
    }
}
