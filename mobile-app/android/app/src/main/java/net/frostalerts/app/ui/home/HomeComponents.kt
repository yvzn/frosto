package net.frostalerts.app.ui.home

import android.text.format.DateFormat
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.VerticalDivider
import androidx.compose.foundation.layout.IntrinsicSize
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.calculateEndPadding
import androidx.compose.foundation.layout.calculateStartPadding
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.HorizontalDivider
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
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import java.time.LocalDate
import java.time.format.DateTimeFormatter
import java.util.Locale
import net.frostalerts.app.R
import net.frostalerts.app.data.FrostSummary
import net.frostalerts.app.data.api.ApiError
import net.frostalerts.app.data.api.Forecast
import net.frostalerts.app.data.api.LocationSummary
import net.frostalerts.app.data.formatTemperature
import net.frostalerts.app.data.frostSummary
import net.frostalerts.app.data.isAlert
import net.frostalerts.app.data.usesFahrenheit
import net.frostalerts.app.ui.common.AppAlert
import net.frostalerts.app.ui.common.AppLinkButton
import net.frostalerts.app.ui.common.AppPrimaryButton
import net.frostalerts.app.ui.common.Illustration
import net.frostalerts.app.ui.common.Placeholder
import net.frostalerts.app.ui.theme.frostColors

/** List with pull to refresh, centered on large screens. Messages go to the snackbar: the list never moves. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
internal fun RefreshableList(
    state: HomeState,
    onRefresh: () -> Unit,
    padding: PaddingValues,
    content: LazyListScope.() -> Unit,
) {
    val direction = LocalLayoutDirection.current
    PullToRefreshBox(
        isRefreshing = state.refreshing,
        onRefresh = onRefresh,
        modifier = Modifier
            .fillMaxSize()
            .padding(
                start = padding.calculateStartPadding(direction),
                top = padding.calculateTopPadding(),
                end = padding.calculateEndPadding(direction),
            ),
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

private val MAX_WIDTH = 640.dp

/** Nothing to show at all: the illustration, the error and the way to try again. */
@Composable
internal fun LoadFailed(message: String, onRetry: () -> Unit) {
    Column(
        verticalArrangement = Arrangement.spacedBy(16.dp),
        modifier = Modifier.padding(vertical = 16.dp),
    ) {
        Illustration(R.drawable.illustration_help)
        AppAlert(message)
        AppPrimaryButton(text = stringResource(R.string.retry), onClick = onRetry)
    }
}

/** A failure of the weather provider is not a failure of the app: say which part is missing. */
@Composable
internal fun forecastErrorMessage(error: ApiError): String =
    if (error == ApiError.Network) stringResource(R.string.network_failed_short)
    else stringResource(R.string.forecast_failed_short)

/** One line inside a card or under the summary: what is missing, and the way to try again. */
@Composable
internal fun ForecastFailed(error: ApiError, onRetry: () -> Unit) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        Icon(
            painter = painterResource(R.drawable.ic_error),
            contentDescription = null,
            tint = MaterialTheme.colorScheme.error,
            modifier = Modifier.size(20.dp),
        )
        Text(
            text = forecastErrorMessage(error),
            style = MaterialTheme.typography.bodyMedium,
            modifier = Modifier
                .padding(start = 8.dp)
                .weight(1f, fill = false),
        )
        AppLinkButton(text = stringResource(R.string.retry), onClick = onRetry, style = MaterialTheme.typography.bodyMedium)
    }
}

/** The same location name on all screens. Never falls back to the id (spec 7). */
@Composable
internal fun placeName(city: String?, country: String?): String =
    listOfNotNull(city, country)
        .filter { it.isNotBlank() }
        .joinToString(", ")
        .ifEmpty { stringResource(R.string.location_unnamed) }

@Composable
internal fun temperature(location: LocationSummary, celsius: Double): String =
    formatTemperature(celsius, location.usesFahrenheit, currentLocale())

/**
 * "Frost Tue & Wed" with the snowflake, or "No frost expected" with a check: a plain line, not a pill,
 * since only the card around it can be tapped. The icon says the same as the color.
 */
@Composable
internal fun FrostStatus(location: LocationSummary, days: List<Forecast>, modifier: Modifier = Modifier) {
    val summary = location.frostSummary(days)
    val none = summary == FrostSummary.None
    // On the plain card, in both themes: the brand blue for frost, the success green otherwise
    val color = if (none) MaterialTheme.frostColors.onSuccessContainer else MaterialTheme.colorScheme.primary
    Row(
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(6.dp),
        modifier = modifier.semantics(mergeDescendants = true) { },
    ) {
        Icon(
            painter = painterResource(if (none) R.drawable.ic_check else R.drawable.ic_snowflake),
            contentDescription = null,
            tint = color,
            modifier = Modifier.size(20.dp),
        )
        Text(frostText(summary), style = MaterialTheme.typography.titleSmall, color = color)
    }
}

@Composable
private fun frostText(summary: FrostSummary): String = when (summary) {
    FrostSummary.None -> stringResource(R.string.no_frost)
    FrostSummary.EveryDay -> stringResource(R.string.frost_every_day)
    is FrostSummary.Many -> pluralStringResource(R.plurals.frost_on_many, summary.more, summary.more, shortDayLabel(summary.first))
    is FrostSummary.Days -> {
        val names = summary.dates.map { shortDayLabel(it) }
        when (names.size) {
            1 -> stringResource(R.string.frost_on_1, names[0])
            2 -> stringResource(R.string.frost_on_2, names[0], names[1])
            else -> stringResource(R.string.frost_on_3, names[0], names[1], names[2])
        }
    }
}

/**
 * The next days side by side, as plain columns between thin lines: information, not buttons.
 * Only frost days get a fill: ice blue with the snowflake, never the color alone (spec 6.7).
 */
@Composable
internal fun DayColumns(location: LocationSummary, days: List<Forecast>) {
    Row(
        modifier = Modifier
            .fillMaxWidth()
            .height(IntrinsicSize.Min),
    ) {
        days.forEachIndexed { index, day ->
            if (index > 0) VerticalDivider(Modifier.padding(vertical = 4.dp))
            DayColumn(location, day, Modifier.weight(1f))
        }
    }
}

@Composable
private fun DayColumn(location: LocationSummary, forecast: Forecast, modifier: Modifier) {
    val alert = location.isAlert(forecast)
    val color = if (alert) MaterialTheme.colorScheme.onTertiaryContainer else MaterialTheme.colorScheme.onSurface
    val day = columnDayLabel(forecast.date)
    val minimum = temperature(location, forecast.minimum)
    val frost = stringResource(R.string.frost_day)
    val minLabel = stringResource(R.string.forecast_min_label)

    Column(
        horizontalAlignment = Alignment.CenterHorizontally,
        modifier = modifier
            .padding(horizontal = 4.dp)
            .then(if (alert) Modifier.background(MaterialTheme.colorScheme.tertiaryContainer, FROST_SHAPE) else Modifier)
            .padding(horizontal = 4.dp, vertical = 6.dp)
            .clearAndSetSemantics {
                contentDescription = listOfNotNull(day, "$minLabel $minimum", frost.takeIf { alert }).joinToString(", ")
            },
    ) {
        // Shrinks rather than cut "Aujourd'hui" with large fonts: the column is a third of a small phone
        val dayStyle = MaterialTheme.typography.labelMedium
        Text(
            text = day,
            style = dayStyle,
            color = color,
            maxLines = 1,
            autoSize = TextAutoSize.StepBased(minFontSize = 8.sp, maxFontSize = dayStyle.fontSize),
        )
        Spacer(Modifier.height(4.dp))
        Row(verticalAlignment = Alignment.CenterVertically) {
            if (alert) {
                Icon(painterResource(R.drawable.ic_snowflake), null, tint = color, modifier = Modifier.size(16.dp))
                Spacer(Modifier.size(4.dp))
            }
            val minimumStyle = MaterialTheme.typography.titleSmall
            Text(
                text = minimum,
                style = minimumStyle,
                color = color,
                maxLines = 1,
                autoSize = TextAutoSize.StepBased(minFontSize = 8.sp, maxFontSize = minimumStyle.fontSize),
            )
        }
    }
}

/** Smaller corners than buttons and cards, so that a frost day does not look like something to tap. */
internal val FROST_SHAPE = RoundedCornerShape(3.dp)

/** Card being loaded: the same shape as the real one, so nothing jumps when it arrives. */
@Composable
internal fun DayColumnsPlaceholder() {
    Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
        repeat(NEXT_NIGHTS) { Placeholder(Modifier.weight(1f), height = 56.dp) }
    }
}

/**
 * One day of the detail. The minimum decides frost: it comes first and stands out; the maximum is grey.
 * At or below the threshold: ice blue and a snowflake, never the color alone (spec 6.7).
 */
@Composable
internal fun ForecastRow(location: LocationSummary, forecast: Forecast) {
    val alert = location.isAlert(forecast)
    val contentColor =
        if (alert) MaterialTheme.colorScheme.onTertiaryContainer else MaterialTheme.colorScheme.onSurface
    // Grey has too little contrast on ice blue: the dark text is kept there, lighter by its weight only
    val mutedColor = if (alert) contentColor else MaterialTheme.colorScheme.onSurfaceVariant

    Row(
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(8.dp),
        modifier = Modifier
            .fillMaxWidth()
            .then(
                if (alert) Modifier.background(MaterialTheme.colorScheme.tertiaryContainer, FROST_SHAPE)
                else Modifier
            )
            .padding(horizontal = 12.dp, vertical = 8.dp)
            .semantics(mergeDescendants = true) { },
    ) {
        Text(
            text = longDayLabel(forecast.date),
            style = MaterialTheme.typography.bodyLarge,
            color = contentColor,
            modifier = Modifier.weight(1f),
        )
        if (alert) {
            Icon(
                painter = painterResource(R.drawable.ic_snowflake),
                contentDescription = stringResource(R.string.frost_day),
                tint = contentColor,
                modifier = Modifier.size(20.dp),
            )
        }
        Column(horizontalAlignment = Alignment.End) {
            Row(verticalAlignment = Alignment.Bottom) {
                Text(
                    text = stringResource(R.string.forecast_min_label),
                    style = MaterialTheme.typography.bodyMedium,
                    color = mutedColor,
                    modifier = Modifier.padding(end = 4.dp),
                )
                Text(temperature(location, forecast.minimum), style = MaterialTheme.typography.titleSmall, color = contentColor)
            }
            Text(
                text = stringResource(R.string.forecast_max_label) + " " + temperature(location, forecast.maximum),
                style = MaterialTheme.typography.bodyMedium,
                color = mutedColor,
            )
        }
    }
}

/** Same credit as on the website. */
@Composable
internal fun WeatherCredit() {
    val uriHandler = LocalUriHandler.current
    val url = stringResource(R.string.weather_credit_url)
    // Small grey footer under a thin line, the same on Home and on the detail: a credit, not an action
    Column(Modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally) {
        HorizontalDivider()
        AppLinkButton(
            text = stringResource(R.string.weather_credit),
            onClick = { uriHandler.openUri(url) },
            style = MaterialTheme.typography.bodySmall,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            modifier = Modifier.padding(top = 4.dp),
        )
    }
}

/** "Today", else `Thursday, Dec 17` or `Jeudi 17 déc.`, for a row of the detail. */
@Composable
internal fun longDayLabel(date: LocalDate): String {
    if (date == today()) return stringResource(R.string.today)
    val locale = currentLocale()
    return formatted(date, "EEEEdMMM").replaceFirstChar { it.titlecase(locale) }
}

/** "Today", else `Tue` or `Mar.`, for a column header. */
@Composable
internal fun columnDayLabel(date: LocalDate): String {
    if (date == today()) return stringResource(R.string.today)
    val locale = currentLocale()
    return formatted(date, "EEE").replaceFirstChar { it.titlecase(locale) }
}

/** "today", else `Tue` or `mar.`, inside a sentence ("Frost today & Tue"). */
@Composable
internal fun shortDayLabel(date: LocalDate): String {
    if (date == today()) return stringResource(R.string.today).lowercase(currentLocale())
    return formatted(date, "EEE")
}

/** In the language of the app. */
@Composable
private fun formatted(date: LocalDate, skeleton: String): String {
    val locale = currentLocale()
    val formatter = remember(locale, skeleton) {
        DateTimeFormatter.ofPattern(DateFormat.getBestDateTimePattern(locale, skeleton), locale)
    }
    return date.format(formatter)
}

/** The day of the phone: the forecast starts today at the location, and users are near their locations. */
private fun today(): LocalDate = LocalDate.now()

@Composable
private fun currentLocale(): Locale = LocalConfiguration.current.locales[0]
