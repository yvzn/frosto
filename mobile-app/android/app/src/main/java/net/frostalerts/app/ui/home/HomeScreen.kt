package net.frostalerts.app.ui.home

import androidx.annotation.DrawableRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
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
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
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
import net.frostalerts.app.data.isAlert
import net.frostalerts.app.push.Notifications
import net.frostalerts.app.ui.common.AppCard
import net.frostalerts.app.ui.common.AppPrimaryButton
import net.frostalerts.app.ui.common.AppSecondaryButton
import net.frostalerts.app.ui.common.AppTopBar
import net.frostalerts.app.ui.common.Illustration
import net.frostalerts.app.ui.common.errorMessage
import net.frostalerts.app.ui.theme.FrostAlertTheme
import net.frostalerts.app.ui.theme.frostColors
import net.frostalerts.app.ui.theme.lead

/** Days shown for each location of the list; the detail screen shows all of them. */
private const val NEXT_NIGHTS = 3

/** Locations, pending or no location screen (spec 6.2, screens 5 and 8). */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun HomeScreen(
    state: HomeState,
    email: String,
    onRefresh: () -> Unit,
    onOpenLocation: (id: String) -> Unit,
    onSignUp: () -> Unit,
    onOpenSettings: () -> Unit,
) {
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
    ) { padding ->
        val alertsEnabled = frostAlertsEnabled()
        RefreshableList(state, onRefresh, padding) {
            if (!alertsEnabled) item { NotificationsDisabledBanner() }
            when (val content = state.content) {
                HomeContent.Loading -> item { LoadingIndicator() }
                is HomeContent.Failed -> item { LoadFailed(errorMessage(content.error), onRefresh) }
                is HomeContent.Locations -> locations(content, onOpenLocation)
                is HomeContent.Pending -> pending(content)
                HomeContent.NoLocation -> item { NoLocation(email, onSignUp) }
            }
        }
    }
}

/** Read again when the user comes back from the system settings. */
@Composable
private fun frostAlertsEnabled(): Boolean {
    val context = LocalContext.current
    var enabled by remember { mutableStateOf(Notifications.areFrostAlertsEnabled(context)) }
    LifecycleResumeEffect(Unit) {
        enabled = Notifications.areFrostAlertsEnabled(context)
        onPauseOrDispose { }
    }
    return enabled
}

@Composable
private fun NotificationsDisabledBanner() {
    val context = LocalContext.current
    val colors = MaterialTheme.frostColors
    // Bootstrap `.alert-warning`: a setting to check, not an error
    AppCard(
        containerColor = colors.warningContainer,
        contentColor = colors.onWarningContainer,
        borderColor = colors.warningBorder,
        modifier = Modifier.fillMaxWidth(),
    ) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(stringResource(R.string.notifications_disabled), style = MaterialTheme.typography.bodyLarge)
            AppSecondaryButton(
                text = stringResource(R.string.notifications_open_settings),
                onClick = { context.startActivity(Notifications.settingsIntent(context)) },
                color = colors.onWarningContainer,
            )
        }
    }
}

private fun LazyListScope.locations(content: HomeContent.Locations, onOpenLocation: (id: String) -> Unit) {
    items(content.items, key = { it.location.id }) { item ->
        LocationCard(item, onClick = { onOpenLocation(item.location.id) })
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

@Composable
private fun LocationCard(item: LocationItem, onClick: () -> Unit) {
    val location = item.location
    AppCard(onClick = onClick, modifier = Modifier.fillMaxWidth()) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(placeName(location.city, location.country), style = MaterialTheme.typography.titleMedium)
            Text(
                text = thresholdText(location),
                style = MaterialTheme.typography.bodyMedium,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
            )

            when (val forecast = item.forecast) {
                ForecastState.Loading -> LoadingIndicator()
                is ForecastState.Failed -> Text(
                    text = forecastErrorMessage(forecast.error),
                    color = MaterialTheme.colorScheme.error,
                )
                is ForecastState.Loaded -> {
                    // From all the days: frost after the nights listed below must not be missed
                    val firstAlert = forecast.days.firstOrNull { location.isAlert(it) }
                    Text(
                        text = if (firstAlert == null) stringResource(R.string.forecast_no_alert)
                        else stringResource(R.string.forecast_alert_on, dayLabel(firstAlert.date)),
                        style = MaterialTheme.typography.titleSmall,
                    )
                    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        forecast.days.take(NEXT_NIGHTS).forEach { ForecastRow(location, it, showMaximum = false) }
                    }
                }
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

@Composable
private fun PendingCard(signUp: PendingSignUp) {
    AppCard(Modifier.fillMaxWidth()) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Text(placeName(signUp.city, signUp.country), style = MaterialTheme.typography.titleMedium)
            Text(
                text = stringResource(R.string.pending_status),
                style = MaterialTheme.typography.bodyMedium,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
        }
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
