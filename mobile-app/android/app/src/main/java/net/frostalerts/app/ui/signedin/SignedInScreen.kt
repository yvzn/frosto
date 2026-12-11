package net.frostalerts.app.ui.signedin

import androidx.appcompat.app.AppCompatDelegate
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.core.os.LocaleListCompat
import kotlinx.coroutines.launch
import net.frostalerts.app.R
import net.frostalerts.app.data.AuthRepository
import net.frostalerts.app.ui.common.ScreenColumn

/** Temporary home screen until the locations screens (step 6): who is signed in, language, logout. */
@Composable
fun SignedInScreen(email: String, auth: AuthRepository) {
    val scope = rememberCoroutineScope()
    var loggingOut by remember { mutableStateOf(false) }

    ScreenColumn {
        Text(
            text = stringResource(R.string.signed_in_title),
            style = MaterialTheme.typography.headlineSmall,
            modifier = Modifier.semantics { heading() },
        )
        Text(stringResource(R.string.signed_in_body, email), style = MaterialTheme.typography.bodyLarge)
        Text(stringResource(R.string.signed_in_next), style = MaterialTheme.typography.bodyMedium)

        HorizontalDivider()
        LanguagePicker()
        HorizontalDivider()

        OutlinedButton(
            onClick = {
                loggingOut = true
                scope.launch { auth.logout() }
            },
            enabled = !loggingOut,
            modifier = Modifier.fillMaxWidth(),
        ) {
            Text(stringResource(R.string.logout))
        }
    }
}

/**
 * Per-app language (spec 6.5): "" follows the system. AppCompat recreates the activity
 * and, below Android 13, stores the choice itself (autoStoreLocales in the manifest).
 */
@Composable
private fun LanguagePicker() {
    val current = AppCompatDelegate.getApplicationLocales().toLanguageTags()
    val options = listOf(
        "" to stringResource(R.string.language_system),
        "en" to stringResource(R.string.language_en),
        "fr" to stringResource(R.string.language_fr),
    )

    Text(
        text = stringResource(R.string.language_title),
        style = MaterialTheme.typography.titleMedium,
        modifier = Modifier.semantics { heading() },
    )
    Column(Modifier.selectableGroup()) {
        options.forEach { (tag, label) ->
            val selected = current.substringBefore('-').substringBefore(',') == tag
            Row(
                verticalAlignment = Alignment.CenterVertically,
                modifier = Modifier
                    .fillMaxWidth()
                    .selectable(
                        selected = selected,
                        role = Role.RadioButton,
                        onClick = {
                            if (!selected) {
                                AppCompatDelegate.setApplicationLocales(LocaleListCompat.forLanguageTags(tag))
                            }
                        },
                    )
                    .padding(vertical = 8.dp),
            ) {
                RadioButton(selected = selected, onClick = null)
                Text(label, modifier = Modifier.padding(start = 12.dp))
            }
        }
    }
}
