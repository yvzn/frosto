package net.frostalerts.app.data

import net.frostalerts.app.data.api.ApiResult
import net.frostalerts.app.data.api.Forecast
import net.frostalerts.app.data.api.LocationsResponse
import net.frostalerts.app.data.api.MobileApi
import net.frostalerts.app.data.api.callForBody

class LocationsRepository(private val api: MobileApi) {
    /** `GET /me/locations`: active locations and pending signups of the user. */
    suspend fun locations(): ApiResult<LocationsResponse> = callForBody({ api.getLocations() }) { it }

    /** `GET /me/locations/{id}/forecast`, sorted by date. */
    suspend fun forecasts(locationId: String): ApiResult<List<Forecast>> =
        callForBody({ api.getForecast(locationId) }) { body -> body.forecasts.sortedBy { it.date } }
}
