package net.frostalerts.app.data.api

import java.time.LocalDate
import kotlinx.coroutines.runBlocking
import kotlinx.serialization.SerializationException
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import retrofit2.Response

/** Answers of mobile-api, as documented in spec 4.2. */
class LocationsJsonTest {

    @Test
    fun `reads locations and pending signups`() {
        val response = ApiClient.json.decodeFromString<LocationsResponse>(
            """
            {"locations":[{"id":"abc","city":"Paris","country":"France","temperatureThreshold":1.5,"temperatureUnit":null}],
             "pending":[{"city":"Lyon","country":null}]}
            """
        )

        assertEquals(listOf(LocationSummary("abc", "Paris", "France", 1.5, null)), response.locations)
        assertEquals(listOf(PendingSignUp("Lyon", null)), response.pending)
    }

    @Test
    fun `reads forecasts and ignores unknown fields`() {
        val response = ApiClient.json.decodeFromString<ForecastResponse>(
            """
            {"location":{"id":"abc","city":"Paris","country":"France","temperatureThreshold":1,"temperatureUnit":"F"},
             "forecasts":[{"date":"2026-12-15","minimum":-2.3,"maximum":4,"isApparentTemperature":true}]}
            """
        )

        assertEquals(listOf(Forecast(LocalDate.of(2026, 12, 15), -2.3, 4.0)), response.forecasts)
    }

    @Test
    fun `an invalid date is a serialization error`() {
        val result = runCatching {
            ApiClient.json.decodeFromString<Forecast>("""{"date":"15/12/2026","minimum":0,"maximum":1}""")
        }
        assertTrue(result.exceptionOrNull() is SerializationException)
    }

    @Test
    fun `an answer that cannot be read is an error, not a crash`() = runBlocking {
        val unreadable = ApiResult.Failure(ApiError.Server(200))
        assertEquals(unreadable, callForBody<String, String>({ throw SerializationException("invalid") }) { it })
        assertEquals(unreadable, callForBody<String, String>({ Response.success(null) }) { it })
    }
}
