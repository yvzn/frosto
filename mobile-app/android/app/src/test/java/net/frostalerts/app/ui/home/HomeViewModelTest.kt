package net.frostalerts.app.ui.home

import java.io.IOException
import java.time.LocalDate
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import net.frostalerts.app.data.LocationsRepository
import net.frostalerts.app.data.api.ApiError
import net.frostalerts.app.data.api.AuthCodeRequest
import net.frostalerts.app.data.api.AuthVerifyRequest
import net.frostalerts.app.data.api.AuthVerifyResponse
import net.frostalerts.app.data.api.Forecast
import net.frostalerts.app.data.api.ForecastResponse
import net.frostalerts.app.data.api.LocationSummary
import net.frostalerts.app.data.api.LocationsResponse
import net.frostalerts.app.data.api.MobileApi
import net.frostalerts.app.data.api.PendingSignUp
import net.frostalerts.app.data.api.PutDeviceRequest
import net.frostalerts.app.data.api.SignUpRequest
import net.frostalerts.app.data.api.SignUpResponse
import okhttp3.ResponseBody.Companion.toResponseBody
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import retrofit2.Response

class HomeViewModelTest {
    private val paris = LocationSummary("id-paris", "Paris", "France", temperatureThreshold = 1.0)
    private val lyon = LocationSummary("id-lyon", "Lyon", "France", temperatureThreshold = 0.0)
    private val pending = PendingSignUp("Nantes", "France")
    private val today = Forecast(LocalDate.of(2026, 12, 15), minimum = -1.0, maximum = 4.0)
    private val tomorrow = Forecast(LocalDate.of(2026, 12, 16), minimum = 2.0, maximum = 6.0)

    private val api = FakeApi()
    private var time = 0L
    private val viewModel = HomeViewModel(
        repository = LocationsRepository(api, currentLang = { "en" }),
        now = { time },
        scope = CoroutineScope(SupervisorJob() + Dispatchers.Unconfined),
    )

    private val content get() = viewModel.state.value.content
    private fun forecastOf(location: LocationSummary) =
        (content as HomeContent.Locations).items.single { it.location == location }.forecast

    @Test
    fun `existing user sees locations with sorted forecasts, and pending signups`() {
        api.locations = { Response.success(LocationsResponse(listOf(paris), listOf(pending))) }
        api.forecast = { Response.success(ForecastResponse(paris, listOf(tomorrow, today))) }

        viewModel.refresh()

        assertEquals(
            HomeContent.Locations(
                listOf(LocationItem(paris, ForecastState.Loaded(listOf(today, tomorrow)))),
                listOf(pending),
            ),
            content,
        )
        assertFalse(viewModel.state.value.refreshing)
    }

    @Test
    fun `user with only pending signups goes to pending`() {
        api.locations = { Response.success(LocationsResponse(pending = listOf(pending))) }
        viewModel.refresh()
        assertEquals(HomeContent.Pending(listOf(pending)), content)
    }

    @Test
    fun `user with nothing is new`() {
        api.locations = { Response.success(LocationsResponse()) }
        viewModel.refresh()
        assertEquals(HomeContent.NoLocation, content)
    }

    @Test
    fun `a failed forecast does not hide the others`() {
        api.locations = { Response.success(LocationsResponse(listOf(paris, lyon))) }
        api.forecast = { id ->
            if (id == paris.id) Response.error(502, "".toResponseBody())
            else Response.success(ForecastResponse(lyon, listOf(today)))
        }

        viewModel.refresh()

        assertEquals(ForecastState.Failed(ApiError.Server(502)), forecastOf(paris))
        assertEquals(ForecastState.Loaded(listOf(today)), forecastOf(lyon))
    }

    @Test
    fun `failure of the first load, then retry`() {
        api.locations = { throw IOException() }
        viewModel.refresh()
        assertEquals(HomeContent.Failed(ApiError.Network), content)

        api.locations = { Response.success(LocationsResponse()) }
        viewModel.refresh()
        assertEquals(HomeContent.NoLocation, content)
    }

    @Test
    fun `failed refresh keeps the previous content and reports the error`() {
        api.locations = { Response.success(LocationsResponse(listOf(paris))) }
        viewModel.refresh()
        val before = content

        api.locations = { throw IOException() }
        viewModel.refresh()
        assertEquals(before, content)
        assertEquals(HomeMessage.RefreshFailed(ApiError.Network), viewModel.state.value.message)

        api.locations = { Response.success(LocationsResponse(listOf(paris))) }
        viewModel.refresh()
        assertNull(viewModel.state.value.message)
    }

    @Test
    fun `a new attempt clears the previous failure, which is shown again if it fails again`() {
        api.locations = { Response.success(LocationsResponse(listOf(paris))) }
        viewModel.refresh()
        api.locations = { throw IOException() }
        viewModel.refresh()

        val blocked = CompletableDeferred<Response<LocationsResponse>>()
        api.locations = { blocked.await() }
        viewModel.refresh()
        assertNull(viewModel.state.value.message)

        blocked.completeExceptionally(IOException())
        assertEquals(HomeMessage.RefreshFailed(ApiError.Network), viewModel.state.value.message)
    }

    @Test
    fun `a message is cleared once shown, not when another one replaced it`() {
        api.locations = { Response.success(LocationsResponse(listOf(paris))) }
        viewModel.refresh()
        api.locations = { throw IOException() }
        viewModel.refresh()

        viewModel.onLocationGone()
        viewModel.onMessageShown(HomeMessage.RefreshFailed(ApiError.Network))
        assertEquals(HomeMessage.LocationGone, viewModel.state.value.message)

        viewModel.onMessageShown(HomeMessage.LocationGone)
        assertNull(viewModel.state.value.message)
    }

    @Test
    fun `a failed first load is not a message, as nothing is on screen to keep`() {
        api.locations = { throw IOException() }
        viewModel.refresh()
        assertEquals(HomeContent.Failed(ApiError.Network), content)
        assertNull(viewModel.state.value.message)
    }

    @Test
    fun `previous forecasts stay on screen during a refresh`() {
        api.locations = { Response.success(LocationsResponse(listOf(paris))) }
        viewModel.refresh()

        val answer = CompletableDeferred<Response<ForecastResponse>>()
        api.forecast = { answer.await() }
        viewModel.refresh()
        assertTrue(viewModel.state.value.refreshing)
        assertEquals(ForecastState.Loaded(listOf(today)), forecastOf(paris))

        answer.complete(Response.success(ForecastResponse(paris, listOf(tomorrow))))
        assertFalse(viewModel.state.value.refreshing)
        assertEquals(ForecastState.Loaded(listOf(tomorrow)), forecastOf(paris))
    }

    @Test
    fun `refreshIfStale loads again only when the data is old`() {
        api.locations = { Response.success(LocationsResponse(listOf(paris))) }
        viewModel.refreshIfStale()
        time = HomeViewModel.MAX_AGE_MS - 1
        viewModel.refreshIfStale()
        assertEquals(1, api.locationCalls)

        time = HomeViewModel.MAX_AGE_MS
        viewModel.refreshIfStale()
        assertEquals(2, api.locationCalls)
    }

    @Test
    fun `refreshIfStale loads again after a failed forecast`() {
        api.locations = { Response.success(LocationsResponse(listOf(paris))) }
        api.forecast = { Response.error(502, "".toResponseBody()) }
        viewModel.refreshIfStale()
        viewModel.refreshIfStale()
        assertEquals(2, api.locationCalls)
    }

    @Test
    fun `refreshIfStale loads again when a forecast fails after a successful load`() {
        api.locations = { Response.success(LocationsResponse(listOf(paris))) }
        viewModel.refreshIfStale()
        api.forecast = { Response.error(502, "".toResponseBody()) }
        viewModel.refresh()

        viewModel.refreshIfStale()

        assertEquals(3, api.locationCalls)
    }

    private inner class FakeApi : MobileApi {
        var locationCalls = 0
        var locations: suspend () -> Response<LocationsResponse> = { error("not expected") }
        var forecast: suspend (String) -> Response<ForecastResponse> =
            { Response.success(ForecastResponse(paris, listOf(today))) }

        override suspend fun getLocations(): Response<LocationsResponse> {
            locationCalls++
            return locations()
        }

        override suspend fun getForecast(locationId: String) = forecast(locationId)

        override suspend fun health(): Response<Unit> = error("not expected")
        override suspend fun requestCode(body: AuthCodeRequest): Response<Unit> = error("not expected")
        override suspend fun verify(body: AuthVerifyRequest): Response<AuthVerifyResponse> = error("not expected")
        override suspend fun putDevice(body: PutDeviceRequest): Response<Unit> = error("not expected")
        override suspend fun deleteDevice(): Response<Unit> = error("not expected")
        override suspend fun deleteAccount(): Response<Unit> = error("not expected")
        override suspend fun signUp(body: SignUpRequest): Response<SignUpResponse> = error("not expected")
    }
}
