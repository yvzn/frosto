package net.frostalerts.app.data.api

import java.io.IOException
import kotlinx.coroutines.CancellationException
import kotlinx.serialization.SerializationException
import retrofit2.Response

sealed interface ApiResult<out T> {
    data class Success<T>(val value: T) : ApiResult<T>
    data class Failure(val error: ApiError) : ApiResult<Nothing>
}

sealed interface ApiError {
    /** No answer from the server (offline, DNS, timeout). */
    data object Network : ApiError

    /** `400`: invalid input, or invalid / expired code on `/auth/verify`. */
    data object BadRequest : ApiError

    /** `401`: unknown or revoked device token. The session is cleared. */
    data object Unauthorized : ApiError

    /** `403`: Play Integrity check failed (spec 4.5): not the app from Google Play, or Google Play out of date. */
    data object Forbidden : ApiError

    /** `409` on `/auth/verify`: the account deletion is waiting for the admin, sign-in is refused (spec 3.6). */
    data object DeletionPending : ApiError

    /** `410`: this version of the API is retired, the app must be updated (spec 4.7). */
    data object Outdated : ApiError

    /** `429`, with the server's `Retry-After` in seconds when present. */
    data class TooManyRequests(val retryAfterSeconds: Long?) : ApiError

    data class Server(val status: Int) : ApiError
}

internal fun errorFor(status: Int, retryAfterHeader: String?): ApiError = when (status) {
    400 -> ApiError.BadRequest
    401 -> ApiError.Unauthorized
    403 -> ApiError.Forbidden
    409 -> ApiError.DeletionPending
    410 -> ApiError.Outdated
    429 -> ApiError.TooManyRequests(retryAfterHeader?.trim()?.toLongOrNull()?.takeIf { it >= 0 })
    else -> ApiError.Server(status)
}

/** Minutes to show for a `Retry-After` in seconds: rounded up, at least 1. */
internal fun retryAfterMinutes(retryAfterSeconds: Long?): Int =
    if (retryAfterSeconds == null || retryAfterSeconds <= 0) 1 else ((retryAfterSeconds + 59) / 60).toInt()

internal suspend fun <T, R> call(request: suspend () -> Response<T>, transform: (T?) -> R): ApiResult<R> =
    try {
        val response = request()
        if (response.isSuccessful) {
            ApiResult.Success(transform(response.body()))
        } else {
            ApiResult.Failure(errorFor(response.code(), response.headers()["Retry-After"]))
        }
    } catch (e: CancellationException) {
        throw e
    } catch (e: IOException) {
        ApiResult.Failure(ApiError.Network)
    } catch (e: SerializationException) {
        ApiResult.Failure(UNREADABLE)
    }

/** Same as [call], for answers that must have a body. */
internal suspend fun <T : Any, R> callForBody(request: suspend () -> Response<T>, transform: (T) -> R): ApiResult<R> =
    when (val result = call(request) { it }) {
        is ApiResult.Success -> result.value?.let { ApiResult.Success(transform(it)) } ?: ApiResult.Failure(UNREADABLE)
        is ApiResult.Failure -> result
    }

/** Successful status, but the answer is missing or cannot be read. */
private val UNREADABLE = ApiError.Server(200)
