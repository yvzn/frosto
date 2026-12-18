package net.frostalerts.app.data

import net.frostalerts.app.data.api.ApiResult
import net.frostalerts.app.data.api.Forecast
import net.frostalerts.app.data.api.LocationsResponse
import net.frostalerts.app.data.api.MobileApi
import net.frostalerts.app.data.api.SignUpRequest
import net.frostalerts.app.data.api.callForBody

/** @param currentLang language the app is displayed in, sent with the signup for the alerts (spec 6.5) */
class LocationsRepository(private val api: MobileApi, private val currentLang: () -> String) {
    /** `GET /me/locations`: active locations and pending signups of the user. */
    suspend fun locations(): ApiResult<LocationsResponse> = callForBody({ api.getLocations() }) { it }

    /** `GET /me/locations/{id}/forecast`, sorted by date. */
    suspend fun forecasts(locationId: String): ApiResult<List<Forecast>> =
        callForBody({ api.getForecast(locationId) }) { body -> body.forecasts.sortedBy { it.date } }

    /** `POST /me/signup`: the request then waits for validation, with the verified email of the session. */
    suspend fun signUp(city: String, zipCode: String, country: String, fahrenheit: Boolean): ApiResult<Unit> =
        callForBody({
            api.signUp(
                SignUpRequest(
                    city = city.trim(),
                    zipCode = zipCode.trim().ifEmpty { null },
                    country = country.trim(),
                    temperatureUnit = if (fahrenheit) "F" else "C",
                    lang = currentLang(),
                ),
            )
        }) { }
}
