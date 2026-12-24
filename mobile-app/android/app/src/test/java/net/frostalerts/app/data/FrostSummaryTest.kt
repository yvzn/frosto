package net.frostalerts.app.data

import java.time.LocalDate
import net.frostalerts.app.data.api.Forecast
import net.frostalerts.app.data.api.LocationSummary
import org.junit.Assert.assertEquals
import org.junit.Test

class FrostSummaryTest {
    private val location = LocationSummary("id", temperatureThreshold = 1.0)
    private val monday = LocalDate.of(2026, 12, 21)

    /** One day per minimum, from Monday. */
    private fun week(vararg minimums: Double) =
        minimums.mapIndexed { i, min -> Forecast(monday.plusDays(i.toLong()), minimum = min, maximum = min + 5) }

    @Test
    fun `no frost day`() {
        assertEquals(FrostSummary.None, location.frostSummary(week(3.0, 2.0, 1.1)))
        assertEquals(FrostSummary.None, location.frostSummary(emptyList()))
    }

    @Test
    fun `names every frost day up to three, at or below the threshold`() {
        assertEquals(
            FrostSummary.Days(listOf(monday.plusDays(1), monday.plusDays(2))),
            location.frostSummary(week(3.0, 1.0, -2.0, 4.0)),
        )
        assertEquals(
            FrostSummary.Days(listOf(monday, monday.plusDays(3), monday.plusDays(6))),
            location.frostSummary(week(0.0, 3.0, 3.0, -1.0, 3.0, 3.0, 0.5)),
        )
    }

    @Test
    fun `frost after the days shown on the card is not missed`() {
        assertEquals(FrostSummary.Days(listOf(monday.plusDays(5))), location.frostSummary(week(3.0, 3.0, 3.0, 3.0, 3.0, -1.0, 3.0)))
    }

    @Test
    fun `more than three days gives the first one and how many follow`() {
        assertEquals(
            FrostSummary.Many(first = monday.plusDays(1), more = 3),
            location.frostSummary(week(3.0, 0.0, 0.0, 0.0, 0.0, 3.0, 3.0)),
        )
    }

    @Test
    fun `every day when all the days of a long forecast freeze`() {
        assertEquals(FrostSummary.EveryDay, location.frostSummary(week(0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0)))
        // Three days only: they can all be named
        assertEquals(FrostSummary.Days(listOf(monday, monday.plusDays(1), monday.plusDays(2))), location.frostSummary(week(0.0, 0.0, 0.0)))
    }

    @Test
    fun `days are in date order whatever the order received`() {
        assertEquals(
            FrostSummary.Days(listOf(monday, monday.plusDays(2))),
            location.frostSummary(week(0.0, 3.0, 0.0).reversed()),
        )
    }

    @Test
    fun `threshold is compared in Celsius for a Fahrenheit location`() {
        val fahrenheit = LocationSummary("id", temperatureThreshold = -2.0, temperatureUnit = "F")
        assertEquals(FrostSummary.Days(listOf(monday.plusDays(1))), fahrenheit.frostSummary(week(-1.9, -2.0)))
    }
}
