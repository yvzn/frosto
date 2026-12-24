package net.frostalerts.app.ui.home

import androidx.compose.foundation.lazy.items
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.res.stringResource
import net.frostalerts.app.R
import net.frostalerts.app.ui.common.AppTopBar
import net.frostalerts.app.ui.common.errorMessage

/**
 * Forecast of all the days (spec 6.2, screen 6).
 *
 * @param item null until the locations are loaded (the app was restarted on this screen)
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun LocationScreen(state: HomeState, item: LocationItem?, onRefresh: () -> Unit, onBack: () -> Unit) {
    Scaffold(
        topBar = {
            AppTopBar(
                title = if (item != null) placeName(item.location.city, item.location.country) else "",
                onBack = onBack,
            )
        },
    ) { padding ->
        RefreshableList(state, onRefresh, padding) {
            if (item == null) {
                item {
                    val content = state.content
                    if (content is HomeContent.Failed) LoadFailed(errorMessage(content.error), onRefresh)
                    else LoadingIndicator()
                }
                return@RefreshableList
            }

            item {
                Text(
                    text = thresholdText(item.location),
                    style = MaterialTheme.typography.bodyLarge,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            when (val forecast = item.forecast) {
                ForecastState.Loading -> item { LoadingIndicator() }
                is ForecastState.Failed -> item { ErrorWithRetry(forecastErrorMessage(forecast.error), onRefresh) }
                is ForecastState.Loaded -> {
                    items(forecast.days) { ForecastRow(item.location, it, showMaximum = true) }
                    item { WeatherCredit() }
                }
            }
        }
    }
}
