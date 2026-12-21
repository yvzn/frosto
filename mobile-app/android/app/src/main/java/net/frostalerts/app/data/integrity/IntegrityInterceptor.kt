package net.frostalerts.app.data.integrity

import java.security.MessageDigest
import net.frostalerts.app.data.api.IntegrityChecked
import okhttp3.Interceptor
import okhttp3.Response
import okio.Buffer
import retrofit2.Invocation

/**
 * Adds a Play Integrity token to [IntegrityChecked] calls (spec 4.5), bound to the request by [requestHash]: the route
 * and the exact body bytes sent. Without a token the call goes on: mobile-api decides whether it needs one. When a
 * token may be had later, the call fails with the [java.io.IOException] of [IntegrityTokenSource.token]: a network error.
 * Never logs the token.
 *
 * @param tokens null in debug builds: no token is sent
 * @param basePath path of the base URL, e.g. `/api/`: not part of the route in the hash
 */
internal class IntegrityInterceptor(
    private val tokens: IntegrityTokenSource?,
    private val basePath: String,
) : Interceptor {
    override fun intercept(chain: Interceptor.Chain): Response {
        val request = chain.request()
        val checked = request.tag(Invocation::class.java)
            ?.method()
            ?.isAnnotationPresent(IntegrityChecked::class.java) == true
        if (!checked || tokens == null) {
            return chain.proceed(request)
        }

        val body = Buffer().also { request.body?.writeTo(it) }.readByteArray()
        val token = tokens.token(requestHash(routeOf(request.url.encodedPath, basePath), body))
            ?: return chain.proceed(request)
        return chain.proceed(request.newBuilder().header(HEADER, token).build())
    }

    companion object {
        const val HEADER = "X-Play-Integrity-Token"
    }
}

/** `/api/v1/auth/code` with base path `/api/` gives `v1/auth/code`. */
internal fun routeOf(encodedPath: String, basePath: String): String = encodedPath.removePrefix(basePath)

/** Lowercase hex SHA-256 of the UTF-8 route, a line feed, then the body bytes: same as mobile-api `PlayIntegrity.RequestHash`. */
internal fun requestHash(route: String, body: ByteArray): String {
    val digest = MessageDigest.getInstance("SHA-256")
    digest.update("$route\n".toByteArray(Charsets.UTF_8))
    digest.update(body)
    return digest.digest().joinToString("") { "%02x".format(it) }
}
