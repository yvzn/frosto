package net.frostalerts.app.data

import java.time.LocalDate
import net.frostalerts.app.data.api.Forecast
import net.frostalerts.app.data.api.LocationSummary

/** The answer to "will it freeze at my place?", shown first on the card and on the detail screen. */
sealed interface FrostSummary {
    data object None : FrostSummary

    /** Up to [MAX_LISTED_FROST_DAYS] days, in order: each one is named ("Frost Tue & Wed"). */
    data class Days(val dates: List<LocalDate>) : FrostSummary

    /** More days than can be named: the first one and how many follow ("Frost Tue and 3 more days"). */
    data class Many(val first: LocalDate, val more: Int) : FrostSummary

    /** Frost on every day of the forecast, when there are more than can be named. */
    data object EveryDay : FrostSummary
}

/** More would not fit on one line of a phone. */
const val MAX_LISTED_FROST_DAYS = 3

/** From all the days of the forecast, not only the ones shown on the card: frost later in the week must not be missed. */
fun LocationSummary.frostSummary(days: List<Forecast>): FrostSummary {
    val frost = days.filter { isAlert(it) }.map { it.date }.sorted()
    return when {
        frost.isEmpty() -> FrostSummary.None
        frost.size <= MAX_LISTED_FROST_DAYS -> FrostSummary.Days(frost)
        frost.size == days.size -> FrostSummary.EveryDay
        else -> FrostSummary.Many(frost.first(), frost.size - 1)
    }
}
