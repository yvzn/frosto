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
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.core.os.LocaleListCompat
import androidx.lifecycle.compose.LifecycleResumeEffect
import net.frostalerts.app.BuildConfig
import net.frostalerts.app.R
import net.frostalerts.app.push.Notifications
import net.frostalerts.app.ui.common.BackButton

/** Who is signed in, language, notifications, logout, account deletion, version (spec 6.2, screen 9). */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun SettingsScreen(email: String, onBack: () -> Unit, onLogout: () -> Unit, onDeleteAccount: () -> Unit) {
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
            NotificationState()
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

            TextButton(
                onClick = onDeleteAccount,
                enabled = !loggingOut,
                colors = ButtonDefaults.textButtonColors(contentColor = MaterialTheme.colorScheme.error),
                modifier = Modifier.fillMaxWidth(),
            ) {
                Text(stringResource(R.string.delete_account))
            }

            Text(
                text = stringResource(R.string.settings_version, BuildConfig.VERSION_NAME),
                style = MaterialTheme.typography.bodySmall,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                textAlign = TextAlign.Center,
                modifier = Modifier.fillMaxWidth(),
            )
        }
    }
}

/** Whether this phone shows the frost alerts, read again when the user comes back from the system settings. */
@Composable
private fun NotificationState() {
    val context = LocalContext.current
    var enabled by remember { mutableStateOf(Notifications.areFrostAlertsEnabled(context)) }
    LifecycleResumeEffect(Unit) {
        enabled = Notifications.areFrostAlertsEnabled(context)
        onPauseOrDispose { }
    }

    Text(
        text = stringResource(R.string.notifications_section),
        style = MaterialTheme.typography.titleMedium,
        modifier = Modifier.semantics { heading() },
    )
    Text(
        text = stringResource(if (enabled) R.string.notifications_enabled else R.string.notifications_disabled),
        style = MaterialTheme.typography.bodyLarge,
    )
    OutlinedButton(onClick = { context.startActivity(Notifications.settingsIntent(context)) }) {
        Text(stringResource(R.string.notifications_open_settings))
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
