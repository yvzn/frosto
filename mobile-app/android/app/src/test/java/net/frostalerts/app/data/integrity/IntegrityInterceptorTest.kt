package net.frostalerts.app.data.integrity

import java.io.IOException
import java.util.concurrent.TimeUnit
import net.frostalerts.app.data.api.IntegrityChecked
import okhttp3.Call
import okhttp3.Connection
import okhttp3.Interceptor
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.Protocol
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import okhttp3.Response
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test
import retrofit2.Invocation

class IntegrityInterceptorTest {

    /** Same value in mobile-api `PlayIntegrityTests.RequestHashMatchesTheApp`: both sides must hash alike. */
    @Test
    fun `requestHash matches mobile-api`() {
        assertEquals(
            "a39306e7ec0d04399ca129fc49e7a0662de1868c72ec912a12272d04691f16e0",
            requestHash(ROUTE, BODY.toByteArray()),
        )
    }

    @Test
    fun `routeOf removes the base path`() {
        assertEquals("v1/auth/code", routeOf("/api/v1/auth/code", "/api/"))
        assertEquals("v1/me/signup", routeOf("/v1/me/signup", "/"))
    }

    @Test
    fun `checked call gets a token for its route and body`() {
        val hashes = mutableListOf<String>()
        val chain = FakeChain(request(Api::checked.name))

        IntegrityInterceptor({ hash -> hashes += hash; "token" }, "/api/").intercept(chain)

        assertEquals(listOf(requestHash(ROUTE, BODY.toByteArray())), hashes)
        assertEquals("token", chain.sent!!.header(IntegrityInterceptor.HEADER))
    }

    @Test
    fun `call goes on without token when none can be had`() {
        val chain = FakeChain(request(Api::checked.name))
        IntegrityInterceptor({ null }, "/api/").intercept(chain)
        assertNull(chain.sent!!.header(IntegrityInterceptor.HEADER))
    }

    @Test(expected = IOException::class)
    fun `call fails as a network error when a token may be had later`() {
        IntegrityInterceptor({ throw IOException("busy") }, "/api/").intercept(FakeChain(request(Api::checked.name)))
    }

    @Test
    fun `other calls and debug builds send no token`() {
        val unchecked = FakeChain(request(Api::unchecked.name))
        IntegrityInterceptor({ error("not asked") }, "/api/").intercept(unchecked)
        assertNull(unchecked.sent!!.header(IntegrityInterceptor.HEADER))

        val debug = FakeChain(request(Api::checked.name))
        IntegrityInterceptor(null, "/api/").intercept(debug)
        assertNull(debug.sent!!.header(IntegrityInterceptor.HEADER))
    }

    private interface Api {
        @IntegrityChecked
        fun checked()

        fun unchecked()
    }

    private object NoApi : Api {
        override fun checked() = Unit
        override fun unchecked() = Unit
    }

    private fun request(methodName: String): Request =
        Request.Builder()
            .url("https://example.test/api/$ROUTE")
            .post(BODY.toRequestBody("application/json".toMediaType()))
            .tag(Invocation::class.java, Invocation.of(Api::class.java, NoApi, Api::class.java.getMethod(methodName), emptyList<Any>()))
            .build()

    /** Records the request sent on, answers 200. */
    private class FakeChain(private val request: Request) : Interceptor.Chain {
        var sent: Request? = null

        override fun request(): Request = request

        override fun proceed(request: Request): Response {
            sent = request
            return Response.Builder().request(request).protocol(Protocol.HTTP_1_1).code(200).message("OK").build()
        }

        override fun connection(): Connection? = null
        override fun call(): Call = throw UnsupportedOperationException()
        override fun connectTimeoutMillis(): Int = 0
        override fun withConnectTimeout(timeout: Int, unit: TimeUnit): Interceptor.Chain = this
        override fun readTimeoutMillis(): Int = 0
        override fun withReadTimeout(timeout: Int, unit: TimeUnit): Interceptor.Chain = this
        override fun writeTimeoutMillis(): Int = 0
        override fun withWriteTimeout(timeout: Int, unit: TimeUnit): Interceptor.Chain = this
    }

    private companion object {
        const val ROUTE = "v1/auth/code"
        const val BODY = """{"email":"user@example.com","lang":"en","userConsent":true}"""
    }
}
