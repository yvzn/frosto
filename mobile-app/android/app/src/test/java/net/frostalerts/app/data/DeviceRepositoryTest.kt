package net.frostalerts.app.data

import java.io.IOException
import kotlinx.coroutines.runBlocking
import net.frostalerts.app.data.DeviceRepository.Outcome
import net.frostalerts.app.data.api.AuthCodeRequest
import net.frostalerts.app.data.api.AuthVerifyRequest
import net.frostalerts.app.data.api.AuthVerifyResponse
import net.frostalerts.app.data.api.ForecastResponse
import net.frostalerts.app.data.api.LocationsResponse
import net.frostalerts.app.data.api.MobileApi
import net.frostalerts.app.data.api.PutDeviceRequest
import net.frostalerts.app.data.api.SignUpRequest
import net.frostalerts.app.data.api.SignUpResponse
import okhttp3.ResponseBody.Companion.toResponseBody
import org.junit.Assert.assertEquals
import org.junit.Test
import retrofit2.Response

class DeviceRepositoryTest {
    private var answer: () -> Response<Unit> = { Response.success(204, Unit) }
    private var signedIn = true
    private var available = true
    private var id: String? = "synthetic-id"
    private val requests = mutableListOf<PutDeviceRequest>()

    private val repository = DeviceRepository(
        api = FakeApi(),
        appVersion = "1.2.3",
        isSignedIn = { signedIn },
        isPushAvailable = { available },
        pushId = { id },
        lang = { "fr" },
    )

    private fun register() = runBlocking { repository.register() }

    @Test
    fun `sends the id, language and version`() {
        assertEquals(Outcome.Done, register())
        assertEquals(listOf(PutDeviceRequest("synthetic-id", "fr", "1.2.3")), requests)
    }

    @Test
    fun `does nothing when signed out or without Firebase`() {
        signedIn = false
        assertEquals(Outcome.Done, register())
        signedIn = true
        available = false
        assertEquals(Outcome.Done, register())
        assertEquals(0, requests.size)
    }

    @Test
    fun `retries when the id is not available yet`() {
        id = null
        assertEquals(Outcome.Retry, register())
        assertEquals(0, requests.size)
    }

    @Test
    fun `retries only errors that can go away`() {
        answer = { throw IOException() }
        assertEquals(Outcome.Retry, register())

        val expected = mapOf(
            429 to Outcome.Retry,
            503 to Outcome.Retry,
            400 to Outcome.Done,
            401 to Outcome.Done,
            410 to Outcome.Done,
        )
        expected.forEach { (status, outcome) ->
            answer = { Response.error(status, "".toResponseBody()) }
            assertEquals("HTTP $status", outcome, register())
        }
    }

    private inner class FakeApi : MobileApi {
        override suspend fun putDevice(body: PutDeviceRequest): Response<Unit> {
            requests += body
            return answer()
        }

        override suspend fun health(): Response<Unit> = error("not expected")
        override suspend fun requestCode(body: AuthCodeRequest): Response<Unit> = error("not expected")
        override suspend fun verify(body: AuthVerifyRequest): Response<AuthVerifyResponse> = error("not expected")
        override suspend fun deleteDevice(): Response<Unit> = error("not expected")
        override suspend fun deleteAccount(): Response<Unit> = error("not expected")
        override suspend fun getLocations(): Response<LocationsResponse> = error("not expected")
        override suspend fun getForecast(locationId: String): Response<ForecastResponse> = error("not expected")
        override suspend fun signUp(body: SignUpRequest): Response<SignUpResponse> = error("not expected")
    }
}
