package net.frostalerts.app.data.api

import java.util.concurrent.TimeUnit
import kotlinx.serialization.json.Json
import net.frostalerts.app.BuildConfig
import net.frostalerts.app.data.integrity.IntegrityInterceptor
import net.frostalerts.app.data.integrity.IntegrityTokenSource
import okhttp3.HttpUrl.Companion.toHttpUrl
import okhttp3.Interceptor
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Response
import retrofit2.Invocation
import retrofit2.Retrofit
import retrofit2.converter.kotlinx.serialization.asConverterFactory

object ApiClient {
    internal val json = Json {
        ignoreUnknownKeys = true
        explicitNulls = false
    }

    /** @param integrityTokens null when the build sends no Play Integrity tokens (debug builds) */
    fun create(
        tokenProvider: () -> String?,
        onUnauthorized: () -> Unit,
        integrityTokens: IntegrityTokenSource?,
        onOutdated: () -> Unit,
    ): MobileApi {
        val client = OkHttpClient.Builder()
            .connectTimeout(15, TimeUnit.SECONDS)
            .readTimeout(30, TimeUnit.SECONDS)
            .addInterceptor(OutdatedInterceptor(onOutdated))
            .addInterceptor(AuthInterceptor(tokenProvider, onUnauthorized))
            .addInterceptor(IntegrityInterceptor(integrityTokens, BuildConfig.API_BASE_URL.toHttpUrl().encodedPath))
            .build()

        return Retrofit.Builder()
            .baseUrl(BuildConfig.API_BASE_URL)
            .client(client)
            .addConverterFactory(json.asConverterFactory("application/json".toMediaType()))
            .build()
            .create(MobileApi::class.java)
    }
}

/**
 * Adds the device token to [Authenticated] calls, and reports a `401` on them so the app
 * clears its session and goes back to the welcome screen (spec 6.4).
 * Never logs the token.
 */
internal class AuthInterceptor(
    private val tokenProvider: () -> String?,
    private val onUnauthorized: () -> Unit,
) : Interceptor {
    override fun intercept(chain: Interceptor.Chain): Response {
        val request = chain.request()
        val authenticated = request.tag(Invocation::class.java)
            ?.method()
            ?.isAnnotationPresent(Authenticated::class.java) == true
        if (!authenticated) {
            return chain.proceed(request)
        }

        val token = tokenProvider()
        if (token == null) {
            onUnauthorized()
            return chain.proceed(request)
        }

        val response = chain.proceed(
            request.newBuilder().header("Authorization", "Bearer $token").build()
        )
        if (response.code == 401) {
            onUnauthorized()
        }
        return response
    }
}

/**
 * Reports a `410` on any call: this version of the API is retired (spec 4.7), so nothing works until
 * the app is updated. The app then shows its update screen, whatever screen the call came from.
 */
internal class OutdatedInterceptor(private val onOutdated: () -> Unit) : Interceptor {
    override fun intercept(chain: Interceptor.Chain): Response {
        val response = chain.proceed(chain.request())
        if (response.code == 410) onOutdated()
        return response
    }
}
