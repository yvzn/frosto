package net.frostalerts.app.data

import java.math.BigDecimal
import java.math.RoundingMode
import java.text.NumberFormat
import java.util.Locale
import net.frostalerts.app.data.api.Forecast
import net.frostalerts.app.data.api.LocationSummary

/** The server always sends °C: the unit of the location is only for display. Same rule as batch. */
val LocationSummary.usesFahrenheit: Boolean
    get() = temperatureUnit.equals("F", ignoreCase = true)

/** Same rule as the alerts sent by batch: at or below the threshold. */
fun LocationSummary.isAlert(forecast: Forecast): Boolean = forecast.minimum <= temperatureThreshold

/** `-2.3 °C` or `28 °F`, with the number format of the [locale]. Same rounding as the alerts. */
fun formatTemperature(celsius: Double, fahrenheit: Boolean, locale: Locale): String {
    val value = BigDecimal.valueOf(celsius)
    val displayed = if (fahrenheit) {
        (value * BigDecimal("1.8") + BigDecimal(32)).setScale(0, RoundingMode.HALF_EVEN)
    } else {
        value.setScale(1, RoundingMode.HALF_EVEN)
    }
    val number = NumberFormat.getNumberInstance(locale).format(displayed)
    // No-break space: the unit stays with its number
    return "$number ${if (fahrenheit) "°F" else "°C"}"
}
