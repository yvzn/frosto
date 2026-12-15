package net.frostalerts.app.ui.settings

import androidx.appcompat.app.AppCompatDelegate
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.core.os.LocaleListCompat
import net.frostalerts.app.R
import net.frostalerts.app.ui.common.BackButton

/** Who is signed in, language, logout (spec 6.2, screen 9). */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun SettingsScreen(email: String, onBack: () -> Unit, onLogout: () -> Unit) {
    var loggingOut by remember { mutableStateOf(false) }

    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text(stringResource(R.string.settings_title), Modifier.semantics { heading() }) },
                navigationIcon = { BackButton(onBack) },
            )
        },
    ) { padding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(padding)
                .verticalScroll(rememberScrollState())
                .padding(24.dp),
            verticalArrangement = Arrangement.spacedBy(16.dp),
        ) {
            Text(stringResource(R.string.settings_signed_in, email), style = MaterialTheme.typography.bodyLarge)

            HorizontalDivider()
            LanguagePicker()
            HorizontalDivider()

            OutlinedButton(
                onClick = {
                    loggingOut = true
                    onLogout()
                },
                enabled = !loggingOut,
                modifier = Modifier.fillMaxWidth(),
            ) {
                Text(stringResource(R.string.logout))
            }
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
