package net.frostalerts.app.data.api

import kotlinx.serialization.Serializable
import retrofit2.Response
import retrofit2.http.Body
import retrofit2.http.DELETE
import retrofit2.http.POST

@Serializable
data class AuthCodeRequest(val email: String, val lang: String, val userConsent: Boolean)

@Serializable
data class AuthVerifyRequest(val email: String, val code: String, val installId: String)

@Serializable
data class AuthVerifyResponse(val deviceToken: String)

/** mobile-api endpoints (spec 4.2). Authenticated calls get their bearer token from [AuthInterceptor]. */
interface MobileApi {
    @POST("auth/code")
    suspend fun requestCode(@Body body: AuthCodeRequest): Response<Unit>

    @POST("auth/verify")
    suspend fun verify(@Body body: AuthVerifyRequest): Response<AuthVerifyResponse>

    @DELETE("me/device")
    @Authenticated
    suspend fun deleteDevice(): Response<Unit>
}

/** Marks calls that send `Authorization: Bearer <deviceToken>`. */
@Target(AnnotationTarget.FUNCTION)
@Retention(AnnotationRetention.RUNTIME)
annotation class Authenticated
