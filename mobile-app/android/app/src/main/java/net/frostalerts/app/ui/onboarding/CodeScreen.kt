package net.frostalerts.app.ui.onboarding

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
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
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import net.frostalerts.app.R
import net.frostalerts.app.data.api.ApiError
import net.frostalerts.app.data.isWellFormedCode
import net.frostalerts.app.data.numpadDigit
import net.frostalerts.app.ui.common.ScreenColumn
import net.frostalerts.app.ui.common.errorMessage

@Composable
fun CodeScreen(viewModel: OnboardingViewModel, onChangeEmail: () -> Unit) {
    val state by viewModel.state.collectAsStateWithLifecycle()

    // Autofill or paste of the 6 digits confirms right away
    LaunchedEffect(state.code) {
        if (isWellFormedCode(state.code) && !state.codeInvalid) viewModel.verify()
    }

    if (state.error == ApiError.DeletionPending) {
        DeletionPendingContent(onChangeEmail)
        return
    }

    ScreenColumn {
        Text(
            text = stringResource(R.string.code_title),
            style = MaterialTheme.typography.headlineSmall,
            modifier = Modifier.semantics { heading() },
        )
        Text(stringResource(R.string.code_body, state.sentTo), style = MaterialTheme.typography.bodyLarge)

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

        state.error?.let {
            Text(errorMessage(it), color = MaterialTheme.colorScheme.error)
        }
        if (state.resent) {
            Text(stringResource(R.string.code_resent), style = MaterialTheme.typography.bodyMedium)
        }

        Button(
            onClick = viewModel::verify,
            enabled = !state.busy,
            modifier = Modifier.fillMaxWidth(),
        ) {
            Text(stringResource(R.string.code_verify))
        }

        TextButton(
            onClick = viewModel::resendCode,
            enabled = !state.busy && state.resendSeconds == 0,
            modifier = Modifier.fillMaxWidth(),
        ) {
            Text(
                if (state.resendSeconds > 0) stringResource(R.string.code_resend_in, state.resendSeconds)
                else stringResource(R.string.code_resend)
            )
        }
        TextButton(onClick = onChangeEmail, modifier = Modifier.fillMaxWidth()) {
            Text(stringResource(R.string.code_change_email))
        }
    }
}

/** Sign-in refused because the account deletion is still being processed (spec 3.6). */
@Composable
private fun DeletionPendingContent(onChangeEmail: () -> Unit) {
    // System back too: otherwise the error would stay and show as a generic one on the email screen
    BackHandler(onBack = onChangeEmail)
    ScreenColumn {
        Text(
            text = stringResource(R.string.deletion_pending_title),
            style = MaterialTheme.typography.headlineSmall,
            modifier = Modifier.semantics { heading() },
        )
        Text(stringResource(R.string.deletion_pending_body), style = MaterialTheme.typography.bodyLarge)
        Button(onClick = onChangeEmail, modifier = Modifier.fillMaxWidth()) {
            Text(stringResource(R.string.deletion_pending_back))
        }
    }
}
