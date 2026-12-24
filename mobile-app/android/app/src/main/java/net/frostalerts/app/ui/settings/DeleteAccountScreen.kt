package net.frostalerts.app.ui.settings

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.setValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.launch
import net.frostalerts.app.R
import net.frostalerts.app.data.api.ApiError
import net.frostalerts.app.data.api.ApiResult
import net.frostalerts.app.ui.common.AppAlert
import net.frostalerts.app.ui.common.AppPrimaryButton
import net.frostalerts.app.ui.common.AppSecondaryButton
import net.frostalerts.app.ui.common.FramedScreen
import net.frostalerts.app.ui.common.errorMessage
import net.frostalerts.app.ui.theme.FrostAlertTheme
import net.frostalerts.app.ui.theme.lead

/**
 * Confirmation of the account deletion (spec 3.6): what will happen, as a short list: what stops right away
 * and when the email alerts stop.
 * On success the app goes back to the welcome screen, which says the account is deleted.
 */
@Composable
fun DeleteAccountScreen(onBack: () -> Unit, onDelete: suspend () -> ApiResult<Unit>) {
    val scope = rememberCoroutineScope()
    var deleting by remember { mutableStateOf(false) }
    var error by remember { mutableStateOf<ApiError?>(null) }

    FramedScreen(
        title = stringResource(R.string.delete_account_title),
        onBack = onBack,
        titleIsHeading = true,
        actions = {
            error?.let { AppAlert(errorMessage(it)) }
            AppPrimaryButton(
                text = stringResource(R.string.delete_account_confirm),
                onClick = {
                    deleting = true
                    error = null
                    scope.launch {
                        // On success this screen goes away with the signed-in part of the app
                        val result = onDelete()
                        if (result is ApiResult.Failure) {
                            error = result.error
                            deleting = false
                        }
                    }
                },
                busy = deleting,
                busyText = stringResource(R.string.delete_account_busy),
                // Bootstrap `.btn-danger`
                containerColor = MaterialTheme.colorScheme.error,
                contentColor = MaterialTheme.colorScheme.onError,
            )
            AppSecondaryButton(
                text = stringResource(R.string.cancel),
                onClick = onBack,
                enabled = !deleting,
                modifier = Modifier.fillMaxWidth(),
            )
        },
    ) {
        Text(stringResource(R.string.delete_account_intro), style = MaterialTheme.typography.lead)
        Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Bullet(stringResource(R.string.delete_account_push))
            Bullet(stringResource(R.string.delete_account_email))
        }
    }
}

/** One consequence of the deletion: a short list reads faster than a paragraph. */
@Composable
private fun Bullet(text: String) {
    Row {
        Text("•", style = MaterialTheme.typography.bodyLarge, modifier = Modifier.padding(start = 8.dp, end = 12.dp))
        Text(text, style = MaterialTheme.typography.bodyLarge, modifier = Modifier.weight(1f))
    }
}

@Preview(showBackground = true)
@Composable
private fun DeleteAccountPreview() {
    FrostAlertTheme { DeleteAccountScreen(onBack = {}, onDelete = { ApiResult.Success(Unit) }) }
}
