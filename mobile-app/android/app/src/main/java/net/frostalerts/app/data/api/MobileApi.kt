package net.frostalerts.app.data.api

import kotlinx.serialization.Serializable
import retrofit2.Response
import retrofit2.http.Body
import retrofit2.http.DELETE
import retrofit2.http.GET
import retrofit2.http.POST

@Serializable
data class AuthCodeRequest(val email: String, val lang: String, val userConsent: Boolean)

@Serializable
data class AuthVerifyRequest(val email: String, val code: String, val installId: String)

@Serializable
data class AuthVerifyResponse(val deviceToken: String)

/** Version of mobile-api these models match (spec 4.7). In the code, not in the build config: it changes with the models. */
private const val V1 = "v1"

/** mobile-api endpoints (spec 4.2). Authenticated calls get their bearer token from [AuthInterceptor]. */
interface MobileApi {
    @GET("$V1/healthz")
    suspend fun health(): Response<Unit>

    @POST("$V1/auth/code")
    suspend fun requestCode(@Body body: AuthCodeRequest): Response<Unit>

    @POST("$V1/auth/verify")
    suspend fun verify(@Body body: AuthVerifyRequest): Response<AuthVerifyResponse>

    @DELETE("$V1/me/device")
    @Authenticated
    suspend fun deleteDevice(): Response<Unit>
}

/** Marks calls that send `Authorization: Bearer <deviceToken>`. */
@Target(AnnotationTarget.FUNCTION)
@Retention(AnnotationRetention.RUNTIME)
annotation class Authenticated
