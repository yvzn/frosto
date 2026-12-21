package net.frostalerts.app.ui.home

import android.text.format.DateFormat
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.calculateEndPadding
import androidx.compose.foundation.layout.calculateStartPadding
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import java.time.LocalDate
import java.time.format.DateTimeFormatter
import java.util.Locale
import net.frostalerts.app.R
import net.frostalerts.app.data.api.ApiError
import net.frostalerts.app.data.api.Forecast
import net.frostalerts.app.data.api.LocationSummary
import net.frostalerts.app.data.formatTemperature
import net.frostalerts.app.data.isAlert
import net.frostalerts.app.data.usesFahrenheit
import net.frostalerts.app.ui.common.AppLinkButton
import net.frostalerts.app.ui.common.AppSecondaryButton
import net.frostalerts.app.ui.common.Illustration
import net.frostalerts.app.ui.common.errorMessage

/** List with pull to refresh, centered on large screens. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
internal fun RefreshableList(
    state: HomeState,
    onRefresh: () -> Unit,
    padding: PaddingValues,
    content: LazyListScope.() -> Unit,
) {
    val direction = LocalLayoutDirection.current
    Column(
        horizontalAlignment = Alignment.CenterHorizontally,
        modifier = Modifier
            .fillMaxSize()
            .padding(
                start = padding.calculateStartPadding(direction),
                top = padding.calculateTopPadding(),
                end = padding.calculateEndPadding(direction),
            ),
    ) {
        // Not in the list: added above the first item, it would be out of view
        state.refreshError?.let { error ->
            Box(
                Modifier
                    .widthIn(max = MAX_WIDTH)
                    .fillMaxWidth()
                    .padding(16.dp)
            ) {
                ErrorWithRetry(errorMessage(error), onRefresh)
            }
        }
        PullToRefreshBox(
            isRefreshing = state.refreshing,
            onRefresh = onRefresh,
            modifier = Modifier.weight(1f),
        ) {
            LazyColumn(
                modifier = Modifier
                    .align(Alignment.TopCenter)
                    .widthIn(max = MAX_WIDTH)
                    .fillMaxSize(),
                // The list scrolls behind the navigation bar, but its end stays clear of it
                contentPadding = PaddingValues(16.dp, 16.dp, 16.dp, 16.dp + padding.calculateBottomPadding()),
                verticalArrangement = Arrangement.spacedBy(16.dp),
                content = content,
            )
        }
    }
}

private val MAX_WIDTH = 640.dp

@Composable
internal fun LoadingIndicator() {
    Box(
        modifier = Modifier
            .fillMaxWidth()
            .padding(24.dp),
        contentAlignment = Alignment.Center,
    ) {
        CircularProgressIndicator()
    }
}

@Composable
internal fun ErrorWithRetry(message: String, onRetry: () -> Unit) {
    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Text(message, color = MaterialTheme.colorScheme.error)
        AppSecondaryButton(text = stringResource(R.string.retry), onClick = onRetry)
    }
}

/** Nothing to show at all: the screen has the illustration with the error. */
@Composable
internal fun LoadFailed(message: String, onRetry: () -> Unit) {
    Column(
        verticalArrangement = Arrangement.spacedBy(16.dp),
        modifier = Modifier.padding(vertical = 16.dp),
    ) {
        Illustration(R.drawable.illustration_help)
        ErrorWithRetry(message, onRetry)
    }
}

/** A failure of the weather provider is not a failure of the app: say which part is missing. */
@Composable
internal fun forecastErrorMessage(error: ApiError): String =
    if (error is ApiError.Server) stringResource(R.string.forecast_unavailable) else errorMessage(error)

/** The same location name on all screens. Never falls back to the id (spec 7). */
@Composable
internal fun placeName(city: String?, country: String?): String =
    listOfNotNull(city, country)
        .filter { it.isNotBlank() }
        .joinToString(", ")
        .ifEmpty { stringResource(R.string.location_unnamed) }

@Composable
internal fun thresholdText(location: LocationSummary): String =
    stringResource(
        R.string.location_threshold,
        formatTemperature(location.temperatureThreshold, location.usesFahrenheit, currentLocale()),
    )

/** One day. At or below the threshold: ice blue and a snowflake, never the color alone (spec 6.7). */
@Composable
internal fun ForecastRow(location: LocationSummary, forecast: Forecast, showMaximum: Boolean) {
    val alert = location.isAlert(forecast)
    val locale = currentLocale()
    val contentColor =
        if (alert) MaterialTheme.colorScheme.onTertiaryContainer else MaterialTheme.colorScheme.onSurface

    Row(
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(8.dp),
        modifier = Modifier
            .fillMaxWidth()
            .then(
                if (alert) Modifier.background(MaterialTheme.colorScheme.tertiaryContainer, MaterialTheme.shapes.small)
                else Modifier
            )
            .padding(horizontal = 12.dp, vertical = 8.dp)
            .semantics(mergeDescendants = true) { },
    ) {
        Text(
            text = dayLabel(forecast.date).replaceFirstChar { it.titlecase(locale) },
            style = MaterialTheme.typography.bodyLarge,
            color = contentColor,
            modifier = Modifier.weight(1f),
        )
        if (alert) {
            Icon(
                painter = painterResource(R.drawable.ic_snowflake),
                contentDescription = stringResource(R.string.forecast_alert),
                tint = contentColor,
                modifier = Modifier.size(20.dp),
            )
        }
        Column(horizontalAlignment = Alignment.End) {
            Text(
                text = stringResource(
                    R.string.forecast_minimum,
                    formatTemperature(forecast.minimum, location.usesFahrenheit, locale),
                ),
                style = MaterialTheme.typography.titleSmall,
                color = contentColor,
            )
            if (showMaximum) {
                Text(
                    text = stringResource(
                        R.string.forecast_maximum,
                        formatTemperature(forecast.maximum, location.usesFahrenheit, locale),
                    ),
                    style = MaterialTheme.typography.bodyMedium,
                    color = contentColor,
                )
            }
        }
    }
}

/** Same credit as on the website. */
@Composable
internal fun WeatherCredit() {
    val uriHandler = LocalUriHandler.current
    val url = stringResource(R.string.weather_credit_url)
    AppLinkButton(
        text = stringResource(R.string.weather_credit),
        onClick = { uriHandler.openUri(url) },
        style = MaterialTheme.typography.bodyMedium,
    )
}

/** `Thursday, Dec 17` or `jeudi 17 déc.`, in the language of the app, with the case used inside a sentence. */
@Composable
internal fun dayLabel(date: LocalDate): String {
    val locale = currentLocale()
    val formatter = remember(locale) {
        DateTimeFormatter.ofPattern(DateFormat.getBestDateTimePattern(locale, "EEEEdMMM"), locale)
    }
    return date.format(formatter)
}

@Composable
private fun currentLocale(): Locale = LocalConfiguration.current.locales[0]
