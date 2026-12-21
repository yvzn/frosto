package net.frostalerts.app.data.api

import java.time.LocalDate
import kotlinx.serialization.Serializable
import retrofit2.Response
import retrofit2.http.Body
import retrofit2.http.DELETE
import retrofit2.http.GET
import retrofit2.http.POST
import retrofit2.http.PUT
import retrofit2.http.Path

@Serializable
data class AuthCodeRequest(val email: String, val lang: String, val userConsent: Boolean)

@Serializable
data class AuthVerifyRequest(val email: String, val code: String, val installId: String)

@Serializable
data class AuthVerifyResponse(val deviceToken: String)

/** @property fcmToken Firebase installation id: what FCM needs to reach this phone. Never log it. */
@Serializable
data class PutDeviceRequest(val fcmToken: String, val lang: String, val appVersion: String)

@Serializable
data class LocationsResponse(
    val locations: List<LocationSummary> = emptyList(),
    val pending: List<PendingSignUp> = emptyList(),
)

/**
 * @property id only used to call the forecast endpoint: never shown (spec 7)
 * @property temperatureThreshold always in °C, whatever the [temperatureUnit]
 */
@Serializable
data class LocationSummary(
    val id: String,
    val city: String? = null,
    val country: String? = null,
    val temperatureThreshold: Double,
    val temperatureUnit: String? = null,
)

/** Signup waiting for validation. */
@Serializable
data class PendingSignUp(val city: String? = null, val country: String? = null)

/** @property temperatureUnit `C` or `F`, for display only: the server always sends °C. */
@Serializable
data class SignUpRequest(
    val city: String,
    val zipCode: String?,
    val country: String,
    val temperatureUnit: String,
    val lang: String,
)

@Serializable
data class SignUpResponse(val signupId: String)

@Serializable
data class ForecastResponse(val location: LocationSummary, val forecasts: List<Forecast> = emptyList())

/** Temperatures of one day, always in °C. */
@Serializable
data class Forecast(
    @Serializable(with = LocalDateSerializer::class) val date: LocalDate,
    val minimum: Double,
    val maximum: Double,
)

/** Version of mobile-api these models match (spec 4.7). In the code, not in the build config: it changes with the models. */
private const val V1 = "v1"

/**
 * mobile-api endpoints (spec 4.2). Authenticated calls get their bearer token from [AuthInterceptor],
 * integrity-checked calls their Play Integrity token from `IntegrityInterceptor`.
 */
interface MobileApi {
    @GET("$V1/healthz")
    suspend fun health(): Response<Unit>

    @POST("$V1/auth/code")
    @IntegrityChecked
    suspend fun requestCode(@Body body: AuthCodeRequest): Response<Unit>

    @POST("$V1/auth/verify")
    @IntegrityChecked
    suspend fun verify(@Body body: AuthVerifyRequest): Response<AuthVerifyResponse>

    @PUT("$V1/me/device")
    @Authenticated
    suspend fun putDevice(@Body body: PutDeviceRequest): Response<Unit>

    @DELETE("$V1/me/device")
    @Authenticated
    suspend fun deleteDevice(): Response<Unit>

    /** Account deletion (spec 3.6): every phone of the user is signed out. */
    @DELETE("$V1/me")
    @Authenticated
    suspend fun deleteAccount(): Response<Unit>

    @GET("$V1/me/locations")
    @Authenticated
    suspend fun getLocations(): Response<LocationsResponse>

    @GET("$V1/me/locations/{id}/forecast")
    @Authenticated
    suspend fun getForecast(@Path("id") locationId: String): Response<ForecastResponse>

    @POST("$V1/me/signup")
    @Authenticated
    @IntegrityChecked
    suspend fun signUp(@Body body: SignUpRequest): Response<SignUpResponse>
}

/** Marks calls that send `Authorization: Bearer <deviceToken>`. */
@Target(AnnotationTarget.FUNCTION)
@Retention(AnnotationRetention.RUNTIME)
annotation class Authenticated

/** Marks calls that send a Play Integrity token: mobile-api accepts them only from the genuine app (spec 4.5). */
@Target(AnnotationTarget.FUNCTION)
@Retention(AnnotationRetention.RUNTIME)
annotation class IntegrityChecked
