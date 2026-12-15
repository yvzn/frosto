package net.frostalerts.app.ui.home

import androidx.compose.foundation.lazy.items
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import net.frostalerts.app.R
import net.frostalerts.app.ui.common.BackButton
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
            TopAppBar(
                title = {
                    if (item != null) {
                        Text(placeName(item.location.city, item.location.country), Modifier.semantics { heading() })
                    }
                },
                navigationIcon = { BackButton(onBack) },
            )
        },
    ) { padding ->
        RefreshableList(state, onRefresh, padding) {
            if (item == null) {
                item {
                    val content = state.content
                    if (content is HomeContent.Failed) ErrorWithRetry(errorMessage(content.error), onRefresh)
                    else LoadingIndicator()
                }
                return@RefreshableList
            }

            item { Text(thresholdText(item.location), style = MaterialTheme.typography.titleMedium) }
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
