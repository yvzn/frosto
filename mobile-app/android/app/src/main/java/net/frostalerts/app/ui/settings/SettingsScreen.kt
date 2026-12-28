package net.frostalerts.app.ui.settings

import androidx.appcompat.app.AppCompatDelegate
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.ListItem
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.core.os.LocaleListCompat
import androidx.lifecycle.compose.LifecycleResumeEffect
import net.frostalerts.app.BuildConfig
import net.frostalerts.app.R
import net.frostalerts.app.push.Notifications
import net.frostalerts.app.ui.common.AppSecondaryButton
import net.frostalerts.app.ui.common.AppTopBar
import net.frostalerts.app.ui.theme.frostColors

/**
 * The usual Android settings layout (spec 6.2, screen 9): rows grouped under section headers.
 * The account comes first, so that its two actions are in view without a scroll.
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun SettingsScreen(email: String, onBack: () -> Unit, onLogout: () -> Unit, onDeleteAccount: () -> Unit) {
    var loggingOut by remember { mutableStateOf(false) }

    Scaffold(
        topBar = { AppTopBar(title = stringResource(R.string.settings_title), onBack = onBack) },
    ) { padding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(top = padding.calculateTopPadding())
                .verticalScroll(rememberScrollState())
                // The list scrolls behind the navigation bar, but its end stays clear of it
                .padding(bottom = 16.dp + padding.calculateBottomPadding()),
        ) {
            SectionHeader(stringResource(R.string.settings_account), first = true)
            ListItem(
                overlineContent = { Text(stringResource(R.string.settings_signed_in)) },
                headlineContent = { Text(email) },
            )
            // A pair: the same outlined button, blue for log out and red for the destructive one
            // (Bootstrap `.btn-outline-primary` and `.btn-outline-danger`)
            Column(
                verticalArrangement = Arrangement.spacedBy(8.dp),
                modifier = Modifier.padding(horizontal = 16.dp, vertical = 8.dp),
            ) {
                AppSecondaryButton(
                    text = stringResource(R.string.logout),
                    onClick = {
                        loggingOut = true
                        onLogout()
                    },
                    enabled = !loggingOut,
                    modifier = Modifier.fillMaxWidth(),
                )
                AppSecondaryButton(
                    text = stringResource(R.string.delete_account),
                    onClick = onDeleteAccount,
                    enabled = !loggingOut,
                    color = MaterialTheme.colorScheme.error,
                    modifier = Modifier.fillMaxWidth(),
                )
            }

            SectionHeader(stringResource(R.string.notifications_section_title))
            NotificationState()

            SectionHeader(stringResource(R.string.language_title))
            LanguagePicker()

            SectionHeader(stringResource(R.string.settings_about))
            About()
        }
    }
}

/** Section header of an Android settings screen: small, in the brand color. */
@Composable
private fun SectionHeader(text: String, first: Boolean = false) {
    if (!first) HorizontalDivider(Modifier.padding(top = 8.dp))
    Text(
        text = text,
        style = MaterialTheme.typography.titleSmall,
        color = MaterialTheme.colorScheme.primary,
        modifier = Modifier
            .padding(start = 16.dp, end = 16.dp, top = 16.dp, bottom = 4.dp)
            .semantics { heading() },
    )
}

/** Help, feedback form and terms of use open in the browser, like the website footer; then the credits and the version. */
@Composable
private fun About() {
    val uriHandler = LocalUriHandler.current
    val links = listOf(
        stringResource(R.string.settings_help) to stringResource(R.string.help_url),
        stringResource(R.string.settings_feedback) to stringResource(R.string.feedback_url),
        stringResource(R.string.settings_terms) to stringResource(R.string.legal_url),
        stringResource(R.string.weather_credit) to stringResource(R.string.weather_credit_url),
        stringResource(R.string.illustrations_credit) to stringResource(R.string.illustrations_credit_url),
    )
    links.forEach { (label, url) ->
        ListItem(
            headlineContent = { Text(label) },
            trailingContent = {
                Icon(
                    painter = painterResource(R.drawable.ic_open_in_new),
                    contentDescription = null,
                    tint = MaterialTheme.colorScheme.onSurfaceVariant,
                    modifier = Modifier.size(20.dp),
                )
            },
            modifier = Modifier.clickable(role = Role.Button) { uriHandler.openUri(url) },
        )
    }
    ListItem(
        headlineContent = {
            Text(
                text = stringResource(R.string.settings_version, BuildConfig.VERSION_NAME),
                color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
        },
    )
}

/**
 * Whether this phone shows the frost alerts, read again when the user comes back from the system settings.
 * The icon says the same as the text: the state never depends on the color alone.
 */
@Composable
private fun NotificationState() {
    val context = LocalContext.current
    var enabled by remember { mutableStateOf(Notifications.areFrostAlertsEnabled(context)) }
    LifecycleResumeEffect(Unit) {
        enabled = Notifications.areFrostAlertsEnabled(context)
        onPauseOrDispose { }
    }

    val openLabel = stringResource(R.string.notifications_open_settings)
    ListItem(
        leadingContent = {
            Icon(
                painter = painterResource(if (enabled) R.drawable.ic_check else R.drawable.ic_warning),
                contentDescription = null,
                tint = if (enabled) MaterialTheme.colorScheme.onSurfaceVariant else MaterialTheme.frostColors.onWarningContainer,
            )
        },
        headlineContent = { Text(stringResource(R.string.settings_notifications)) },
        supportingContent = {
            Text(stringResource(if (enabled) R.string.settings_notifications_on else R.string.settings_notifications_off))
        },
        trailingContent = {
            Icon(painterResource(R.drawable.ic_chevron_right), contentDescription = null)
        },
        modifier = Modifier.clickable(onClickLabel = openLabel) {
            context.startActivity(Notifications.settingsIntent(context))
        },
    )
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

    Column(Modifier.selectableGroup()) {
        options.forEach { (tag, label) ->
            val selected = current.substringBefore('-').substringBefore(',') == tag
            ListItem(
                leadingContent = { RadioButton(selected = selected, onClick = null) },
                headlineContent = { Text(label) },
                modifier = Modifier.selectable(
                    selected = selected,
                    role = Role.RadioButton,
                    onClick = {
                        if (!selected) {
                            AppCompatDelegate.setApplicationLocales(LocaleListCompat.forLanguageTags(tag))
                        }
                    },
                ),
            )
        }
    }
}
