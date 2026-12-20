package net.frostalerts.app.ui.home

import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import net.frostalerts.app.data.LocationsRepository
import net.frostalerts.app.data.api.ApiError
import net.frostalerts.app.data.api.AuthCodeRequest
import net.frostalerts.app.data.api.AuthVerifyRequest
import net.frostalerts.app.data.api.AuthVerifyResponse
import net.frostalerts.app.data.api.ForecastResponse
import net.frostalerts.app.data.api.LocationsResponse
import net.frostalerts.app.data.api.MobileApi
import net.frostalerts.app.data.api.PutDeviceRequest
import net.frostalerts.app.data.api.SignUpRequest
import net.frostalerts.app.data.api.SignUpResponse
import net.frostalerts.app.push.NotificationTarget
import okhttp3.ResponseBody.Companion.toResponseBody
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import retrofit2.Response

class SignUpViewModelTest {
    private val api = FakeApi()
    private var sent = 0
    private val viewModel = SignUpViewModel(
        repository = LocationsRepository(api, currentLang = { "fr" }),
        defaultCountry = "France",
        defaultFahrenheit = false,
        scope = CoroutineScope(SupervisorJob() + Dispatchers.Unconfined),
    )

    private val state get() = viewModel.state.value

    @Test
    fun `sends the trimmed form with the language of the app`() {
        viewModel.onCityChange(" Nantes ")
        viewModel.onZipCodeChange(" 44000 ")
        viewModel.onFahrenheitChange(true)

        viewModel.submit { sent++ }

        assertEquals(listOf(SignUpRequest("Nantes", "44000", "France", "F", "fr")), api.requests)
        assertEquals(1, sent)
        assertFalse(state.busy)
    }

    @Test
    fun `empty zip code is left out`() {
        viewModel.onCityChange("Nantes")
        viewModel.submit { sent++ }
        assertNull(api.requests.single().zipCode)
        assertEquals("C", api.requests.single().temperatureUnit)
    }

    @Test
    fun `city and country are required`() {
        viewModel.onCountryChange(" ")

        viewModel.submit { sent++ }

        assertTrue(state.cityMissing)
        assertTrue(state.countryMissing)
        assertTrue(api.requests.isEmpty())
        assertEquals(0, sent)
    }

    @Test
    fun `no error before the first try`() {
        assertFalse(state.cityMissing)
        assertEquals("France", state.country)
    }

    @Test
    fun `server error stays on the form`() {
        api.answer = { Response.error(429, "".toResponseBody()) }
        viewModel.onCityChange("Nantes")

        viewModel.submit { sent++ }

        assertEquals(ApiError.TooManyRequests(null), state.error)
        assertEquals(0, sent)
        assertEquals("Nantes", state.city)
    }

    @Test
    fun `fields are capped to the server limits`() {
        viewModel.onCityChange("a".repeat(150))
        viewModel.onZipCodeChange("1".repeat(30))
        assertEquals(MAX_PLACE_LENGTH, state.city.length)
        assertEquals(MAX_ZIP_CODE_LENGTH, state.zipCode.length)
    }

    @Test
    fun `notification target`() {
        assertEquals(NotificationTarget.Location("id"), NotificationTarget.of("id", "true"))
        assertEquals(NotificationTarget.Locations, NotificationTarget.of(null, "true"))
        assertNull(NotificationTarget.of(null, null))
        assertNull(NotificationTarget.of(null, "false"))
    }

    private class FakeApi : MobileApi {
        val requests = mutableListOf<SignUpRequest>()
        var answer: () -> Response<SignUpResponse> = { Response.success(201, SignUpResponse("signup-1")) }

        override suspend fun signUp(body: SignUpRequest): Response<SignUpResponse> {
            requests += body
            return answer()
        }

        override suspend fun health(): Response<Unit> = error("not expected")
        override suspend fun requestCode(body: AuthCodeRequest): Response<Unit> = error("not expected")
        override suspend fun verify(body: AuthVerifyRequest): Response<AuthVerifyResponse> = error("not expected")
        override suspend fun putDevice(body: PutDeviceRequest): Response<Unit> = error("not expected")
        override suspend fun deleteDevice(): Response<Unit> = error("not expected")
        override suspend fun deleteAccount(): Response<Unit> = error("not expected")
        override suspend fun getLocations(): Response<LocationsResponse> = error("not expected")
        override suspend fun getForecast(locationId: String): Response<ForecastResponse> = error("not expected")
    }
}
