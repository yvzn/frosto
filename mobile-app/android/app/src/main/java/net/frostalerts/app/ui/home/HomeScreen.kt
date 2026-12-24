package net.frostalerts.app.ui.home

import androidx.annotation.DrawableRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.size
import androidx.compose.material3.SnackbarDuration
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.SnackbarResult
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.onClick
import net.frostalerts.app.push.FrostAlertsState
import net.frostalerts.app.push.showNotificationsBanner
import net.frostalerts.app.ui.common.AppSecondaryButton
import androidx.compose.foundation.background
import net.frostalerts.app.ui.common.Placeholder
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.setValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.LifecycleResumeEffect
import java.time.LocalDate
import net.frostalerts.app.R
import net.frostalerts.app.data.api.Forecast
import net.frostalerts.app.data.api.LocationSummary
import net.frostalerts.app.data.api.PendingSignUp
import net.frostalerts.app.push.Notifications
import net.frostalerts.app.ui.common.AppCard
import net.frostalerts.app.ui.common.AppPrimaryButton
import net.frostalerts.app.ui.common.AppTopBar
import net.frostalerts.app.ui.common.Illustration
import net.frostalerts.app.ui.common.errorMessage
import net.frostalerts.app.ui.theme.FrostAlertTheme
import net.frostalerts.app.ui.theme.frostColors
import net.frostalerts.app.ui.theme.lead

/** Days shown for each location of the list; the detail screen shows all of them. */
internal const val NEXT_NIGHTS = 3

/**
 * Locations, pending or no location screen (spec 6.2, screens 5 and 8).
 *
 * @param showNotificationsBanner the frost alerts are off and the user has not dismissed the banner for that
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun HomeScreen(
    state: HomeState,
    email: String,
    onRefresh: () -> Unit,
    onOpenLocation: (id: String) -> Unit,
    onSignUp: () -> Unit,
    onOpenSettings: () -> Unit,
    showNotificationsBanner: Boolean = false,
    onDismissNotificationsBanner: () -> Unit = {},
    onMessageShown: (HomeMessage) -> Unit = {},
) {
    val snackbarHostState = remember { SnackbarHostState() }
    MessageSnackbar(state.message, snackbarHostState, onRetry = onRefresh, onShown = onMessageShown)

    Scaffold(
        topBar = {
            AppTopBar(
                title = stringResource(R.string.home_title),
                actions = {
                    IconButton(onClick = onOpenSettings) {
                        Icon(painterResource(R.drawable.ic_settings), stringResource(R.string.settings_title))
                    }
                },
            )
        },
        snackbarHost = { SnackbarHost(snackbarHostState) },
    ) { padding ->
        RefreshableList(state, onRefresh, padding) {
            if (showNotificationsBanner) {
                item(key = "notifications") { NotificationsDisabledBanner(onDismissNotificationsBanner) }
            }
            when (val content = state.content) {
                HomeContent.Loading -> loadingCards()
                is HomeContent.Failed -> item { LoadFailed(errorMessage(content.error), onRefresh) }
                is HomeContent.Locations -> locations(content, onOpenLocation, onRefresh)
                is HomeContent.Pending -> pending(content)
                HomeContent.NoLocation -> item { NoLocation(email, onSignUp) }
            }
        }
    }
}

/**
 * Shows [message] once, in the same snackbar on Home and on the detail screen. A failed refresh
 * offers "Try again"; the list stays where it is.
 */
@Composable
internal fun MessageSnackbar(
    message: HomeMessage?,
    hostState: SnackbarHostState,
    onRetry: () -> Unit,
    onShown: (HomeMessage) -> Unit,
) {
    val text = when (message) {
        is HomeMessage.RefreshFailed -> stringResource(R.string.refresh_failed)
        HomeMessage.LocationGone -> stringResource(R.string.location_gone)
        null -> null
    }
    val retry = stringResource(R.string.retry)
    LaunchedEffect(message) {
        if (message == null || text == null) return@LaunchedEffect
        val failed = message is HomeMessage.RefreshFailed
        val result = hostState.showSnackbar(
            message = text,
            actionLabel = if (failed) retry else null,
            withDismissAction = !failed,
            duration = if (failed) SnackbarDuration.Long else SnackbarDuration.Short,
        )
        onShown(message)
        if (result == SnackbarResult.ActionPerformed) onRetry()
    }
}

/**
 * Whether to show the banner about notifications on Home, and how to dismiss it. Read again when the user
 * comes back from the system settings. Once they turn the alerts back on, a dismissal is forgotten.
 */
@Composable
internal fun notificationsBanner(
    dismissedFor: FrostAlertsState?,
    onDismissedForChange: (FrostAlertsState?) -> Unit,
): Pair<Boolean, () -> Unit> {
    val context = LocalContext.current
    var current by remember { mutableStateOf(Notifications.frostAlertsState(context)) }
    LifecycleResumeEffect(Unit) {
        current = Notifications.frostAlertsState(context)
        onPauseOrDispose { }
    }
    LaunchedEffect(current, dismissedFor) {
        if (current == FrostAlertsState.Enabled && dismissedFor != null) onDismissedForChange(null)
    }
    return showNotificationsBanner(current, dismissedFor) to { onDismissedForChange(current) }
}

/** Bootstrap `.alert-warning`, compact: a setting to check, not an error, and the user may have chosen it. */
@Composable
private fun NotificationsDisabledBanner(onDismiss: () -> Unit) {
    val context = LocalContext.current
    val colors = MaterialTheme.frostColors
    AppCard(
        containerColor = colors.warningContainer,
        contentColor = colors.onWarningContainer,
        borderColor = colors.warningBorder,
        modifier = Modifier.fillMaxWidth(),
    ) {
        Row(Modifier.padding(start = 16.dp, top = 12.dp)) {
            Icon(painterResource(R.drawable.ic_warning), contentDescription = null, modifier = Modifier.size(24.dp))
            Column(
                Modifier
                    .padding(start = 12.dp)
                    .weight(1f)
            ) {
                Text(stringResource(R.string.notifications_off_banner), style = MaterialTheme.typography.bodyLarge)
                // A real button in the warning colors, away from the close button: easy to see and to hit
                AppSecondaryButton(
                    text = stringResource(R.string.notifications_open_settings),
                    onClick = { context.startActivity(Notifications.settingsIntent(context)) },
                    color = colors.onWarningContainer,
                    modifier = Modifier.padding(top = 8.dp, bottom = 12.dp),
                )
            }
            IconButton(onClick = onDismiss, modifier = Modifier.offset(y = (-8).dp)) {
                Icon(painterResource(R.drawable.ic_close), stringResource(R.string.dismiss))
            }
        }
    }
}

/** Cards of the same shape as the real ones while the list loads: it feels faster than a lone spinner. */
private fun LazyListScope.loadingCards() {
    item(key = "loading") {
        val loading = stringResource(R.string.loading)
        Column(
            verticalArrangement = Arrangement.spacedBy(16.dp),
            modifier = Modifier.clearAndSetSemantics { contentDescription = loading },
        ) {
            repeat(2) {
                AppCard(Modifier.fillMaxWidth()) {
                    Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                        Placeholder(width = 160.dp, height = 24.dp)
                        Placeholder(width = 128.dp, height = 22.dp)
                        DayColumnsPlaceholder()
                        Placeholder(width = 200.dp, height = 14.dp)
                    }
                }
            }
        }
    }
}

private fun LazyListScope.locations(
    content: HomeContent.Locations,
    onOpenLocation: (id: String) -> Unit,
    onRetry: () -> Unit,
) {
    items(content.items, key = { it.location.id }) { item ->
        LocationCard(item, onClick = { onOpenLocation(item.location.id) }, onRetry = onRetry)
    }
    if (content.pending.isNotEmpty()) {
        item {
            Text(
                text = stringResource(R.string.pending_section),
                style = MaterialTheme.typography.headlineSmall,
                modifier = Modifier
                    .padding(top = 8.dp)
                    .semantics { heading() },
            )
        }
        items(content.pending) { PendingCard(it) }
    }
    item { WeatherCredit() }
}

/** Answer first: the frost status, then the next days, then the details in small grey text. */
@Composable
private fun LocationCard(item: LocationItem, onClick: () -> Unit, onRetry: () -> Unit) {
    val location = item.location
    val openLabel = stringResource(R.string.open_forecast)
    AppCard(
        onClick = onClick,
        modifier = Modifier
            .fillMaxWidth()
            .semantics { onClick(label = openLabel) { onClick(); true } },
    ) {
        Column(Modifier.padding(start = 16.dp, end = 8.dp, top = 12.dp, bottom = 16.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Text(
                    text = placeName(location.city, location.country),
                    style = MaterialTheme.typography.titleMedium,
                    modifier = Modifier.weight(1f),
                )
                // Says the card opens more, like a list row
                Icon(
                    painter = painterResource(R.drawable.ic_chevron_right),
                    contentDescription = null,
                    tint = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            Column(
                verticalArrangement = Arrangement.spacedBy(12.dp),
                modifier = Modifier.padding(top = 8.dp, end = 8.dp),
            ) {
                when (val forecast = item.forecast) {
                    ForecastState.Loading -> {
                        Placeholder(width = 128.dp, height = 22.dp)
                        DayColumnsPlaceholder()
                    }
                    is ForecastState.Failed -> ForecastFailed(forecast.error, onRetry)
                    is ForecastState.Loaded -> {
                        FrostStatus(location, forecast.days)
                        DayColumns(location, forecast.days.take(NEXT_NIGHTS))
                    }
                }
                Text(
                    text = stringResource(R.string.card_caption, temperature(location, location.temperatureThreshold)),
                    style = MaterialTheme.typography.bodyMedium,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
        }
    }
}

private fun LazyListScope.pending(content: HomeContent.Pending) {
    item {
        Message(
            illustration = R.drawable.illustration_season_change,
            title = stringResource(R.string.pending_title),
            body = stringResource(R.string.pending_body),
        )
    }
    items(content.signUps) { PendingCard(it) }
}

/** Not tappable, so not a card: a plain row on light grey, without the border and chevron of a location. */
@Composable
private fun PendingCard(signUp: PendingSignUp) {
    Column(
        verticalArrangement = Arrangement.spacedBy(4.dp),
        modifier = Modifier
            .fillMaxWidth()
            .background(MaterialTheme.colorScheme.surfaceContainerLow, MaterialTheme.shapes.medium)
            .padding(16.dp)
            .semantics(mergeDescendants = true) { },
    ) {
        Text(placeName(signUp.city, signUp.country), style = MaterialTheme.typography.titleMedium)
        Text(
            text = stringResource(R.string.pending_status),
            style = MaterialTheme.typography.bodyMedium,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
        )
    }
}

/** New user: signs up in the app (spec 3.3). */
@Composable
private fun NoLocation(email: String, onSignUp: () -> Unit) {
    Column(verticalArrangement = Arrangement.spacedBy(16.dp)) {
        Message(
            illustration = R.drawable.illustration_dashboard,
            title = stringResource(R.string.no_location_title),
            body = stringResource(R.string.no_location_body, email),
        )
        AppPrimaryButton(text = stringResource(R.string.no_location_sign_up), onClick = onSignUp)
    }
}

@Composable
private fun Message(@DrawableRes illustration: Int, title: String, body: String) {
    Column(
        modifier = Modifier
            .fillMaxWidth()
            .padding(vertical = 16.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(16.dp),
    ) {
        Illustration(illustration)
        Text(
            text = title,
            style = MaterialTheme.typography.headlineMedium,
            textAlign = TextAlign.Center,
            modifier = Modifier.semantics { heading() },
        )
        Text(
            text = body,
            style = MaterialTheme.typography.lead,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            textAlign = TextAlign.Center,
        )
    }
}

@Preview
@Composable
private fun LocationsPreview() {
    val today = LocalDate.of(2026, 12, 15)
    val paris = LocationItem(
        LocationSummary("1", "Paris", "France", temperatureThreshold = 1.0),
        ForecastState.Loaded(
            listOf(
                Forecast(today, 3.2, 9.0),
                Forecast(today.plusDays(1), -2.4, 4.0),
                Forecast(today.plusDays(2), 1.0, 5.1),
            ),
        ),
    )
    FrostAlertTheme {
        HomeScreen(
            state = HomeState(HomeContent.Locations(listOf(paris), listOf(PendingSignUp("Lyon", "France")))),
            email = "alex@example.com",
            onRefresh = {},
            onOpenLocation = {},
            onSignUp = {},
            onOpenSettings = {},
        )
    }
}
