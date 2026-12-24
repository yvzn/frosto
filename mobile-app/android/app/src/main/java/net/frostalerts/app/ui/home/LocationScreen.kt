package net.frostalerts.app.ui.home

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.unit.dp
import net.frostalerts.app.R
import net.frostalerts.app.data.api.LocationSummary
import net.frostalerts.app.ui.common.AppTopBar
import net.frostalerts.app.ui.common.Placeholder
import net.frostalerts.app.ui.common.StatusChip
import net.frostalerts.app.ui.common.errorMessage

/**
 * Forecast of all the days (spec 6.2, screen 6): the same answer as the card first, then each day.
 *
 * @param item null until the locations are loaded (the app was restarted on this screen)
 */
@OptIn(ExperimentalMaterial3Api::class, ExperimentalLayoutApi::class)
@Composable
fun LocationScreen(
    state: HomeState,
    item: LocationItem?,
    onRefresh: () -> Unit,
    onBack: () -> Unit,
    onMessageShown: (HomeMessage) -> Unit = {},
) {
    val snackbarHostState = remember { SnackbarHostState() }
    // The list says it when the location is gone: this screen is leaving
    val message = state.message.takeUnless { it == HomeMessage.LocationGone }
    MessageSnackbar(message, snackbarHostState, onRetry = onRefresh, onShown = onMessageShown)

    Scaffold(
        topBar = {
            AppTopBar(
                title = if (item != null) placeName(item.location.city, item.location.country) else "",
                onBack = onBack,
            )
        },
        snackbarHost = { SnackbarHost(snackbarHostState) },
    ) { padding ->
        RefreshableList(state, onRefresh, padding) {
            if (item == null) {
                val content = state.content
                if (content is HomeContent.Failed) item { LoadFailed(errorMessage(content.error), onRefresh) }
                else item { RowsPlaceholder() }
                return@RefreshableList
            }

            item {
                FlowRow(
                    horizontalArrangement = Arrangement.spacedBy(8.dp),
                    verticalArrangement = Arrangement.spacedBy(8.dp),
                    itemVerticalAlignment = Alignment.CenterVertically,
                ) {
                    (item.forecast as? ForecastState.Loaded)?.let { FrostStatus(item.location, it.days) }
                    ThresholdChip(item.location)
                }
            }
            when (val forecast = item.forecast) {
                ForecastState.Loading -> item { RowsPlaceholder() }
                is ForecastState.Failed -> item { ForecastFailed(forecast.error, onRefresh) }
                is ForecastState.Loaded -> {
                    items(forecast.days) { ForecastRow(item.location, it) }
                    item { WeatherCredit() }
                }
            }
        }
    }
}

/** A detail, not a heading: small and neutral. */
@Composable
private fun ThresholdChip(location: LocationSummary) {
    StatusChip(
        text = stringResource(R.string.location_threshold, temperature(location, location.temperatureThreshold)),
        icon = null,
        containerColor = MaterialTheme.colorScheme.secondaryContainer,
        contentColor = MaterialTheme.colorScheme.onSecondaryContainer,
    )
}

@Composable
private fun RowsPlaceholder() {
    val loading = stringResource(R.string.loading)
    Column(
        verticalArrangement = Arrangement.spacedBy(16.dp),
        modifier = Modifier.clearAndSetSemantics { contentDescription = loading },
    ) {
        repeat(NEXT_NIGHTS) { Placeholder(height = 48.dp) }
    }
}
