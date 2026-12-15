package net.frostalerts.app.data

import java.time.LocalDate
import java.util.Locale
import net.frostalerts.app.data.api.Forecast
import net.frostalerts.app.data.api.LocationSummary
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class TemperatureTest {
    private fun location(threshold: Double = 1.0, unit: String? = null) =
        LocationSummary("id", temperatureThreshold = threshold, temperatureUnit = unit)

    private fun minimum(value: Double) = Forecast(LocalDate.of(2026, 12, 15), minimum = value, maximum = 10.0)

    @Test
    fun `alert at or below the threshold`() {
        assertTrue(location(threshold = 1.0).isAlert(minimum(0.9)))
        assertTrue(location(threshold = 1.0).isAlert(minimum(1.0)))
        assertFalse(location(threshold = 1.0).isAlert(minimum(1.1)))
    }

    @Test
    fun `alert is computed in Celsius whatever the unit`() {
        assertTrue(location(threshold = 1.0, unit = "F").isAlert(minimum(1.0)))
        assertFalse(location(threshold = 1.0, unit = "F").isAlert(minimum(1.1)))
    }

    @Test
    fun `unit comes from the location, Celsius by default`() {
        assertTrue(location(unit = "F").usesFahrenheit)
        assertTrue(location(unit = "f").usesFahrenheit)
        assertFalse(location(unit = "C").usesFahrenheit)
        assertFalse(location(unit = null).usesFahrenheit)
    }

    @Test
    fun `formats Celsius with one decimal at most`() {
        assertEquals("-2.3 °C", formatTemperature(-2.3, fahrenheit = false, Locale.US))
        assertEquals("1 °C", formatTemperature(1.0, fahrenheit = false, Locale.US))
        assertEquals("2,5 °C", formatTemperature(2.5, fahrenheit = false, Locale.FRANCE))
    }

    @Test
    fun `formats Fahrenheit without decimals`() {
        assertEquals("34 °F", formatTemperature(1.0, fahrenheit = true, Locale.US))
        assertEquals("28 °F", formatTemperature(-2.3, fahrenheit = true, Locale.US))
    }

    @Test
    fun `never shows minus zero`() {
        assertEquals("0 °C", formatTemperature(-0.04, fahrenheit = false, Locale.US))
    }
}
