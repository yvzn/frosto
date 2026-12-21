package net.frostalerts.app.data.api

import org.junit.Assert.assertEquals
import org.junit.Test

class ApiErrorTest {

    @Test
    fun `errorFor maps status codes`() {
        assertEquals(ApiError.BadRequest, errorFor(400, null))
        assertEquals(ApiError.Unauthorized, errorFor(401, null))
        assertEquals(ApiError.Forbidden, errorFor(403, null))
        assertEquals(ApiError.DeletionPending, errorFor(409, null))
        assertEquals(ApiError.Outdated, errorFor(410, null))
        assertEquals(ApiError.Server(500), errorFor(500, null))
    }

    @Test
    fun `errorFor reads Retry-After seconds on 429`() {
        assertEquals(ApiError.TooManyRequests(120), errorFor(429, " 120 "))
        assertEquals(ApiError.TooManyRequests(null), errorFor(429, null))
        assertEquals(ApiError.TooManyRequests(null), errorFor(429, "Wed, 21 Oct 2026 07:28:00 GMT"))
    }

    @Test
    fun `retryAfterMinutes rounds up with a minimum of one`() {
        assertEquals(1, retryAfterMinutes(null))
        assertEquals(1, retryAfterMinutes(0))
        assertEquals(1, retryAfterMinutes(1))
        assertEquals(1, retryAfterMinutes(60))
        assertEquals(2, retryAfterMinutes(61))
        assertEquals(60, retryAfterMinutes(3600))
    }
}
