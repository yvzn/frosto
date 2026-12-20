package net.frostalerts.app.data

import net.frostalerts.app.data.api.ApiError
import net.frostalerts.app.data.api.ApiResult
import net.frostalerts.app.data.api.MobileApi
import net.frostalerts.app.data.api.PutDeviceRequest
import net.frostalerts.app.data.api.call

/**
 * Registers this phone to receive pushes.
 *
 * @param isSignedIn waits for the session to be loaded
 * @param pushId Firebase installation id, null when it is not available right now
 */
class DeviceRepository(
    private val api: MobileApi,
    private val appVersion: String,
    private val isSignedIn: suspend () -> Boolean,
    private val isPushAvailable: () -> Boolean,
    private val pushId: suspend () -> String?,
    private val lang: suspend () -> String,
) {
    enum class Outcome { Done, Retry }

    /** `PUT /me/device`. [Outcome.Done] also when there is nothing to do, or when trying again would not help. */
    suspend fun register(): Outcome {
        if (!isPushAvailable() || !isSignedIn()) return Outcome.Done
        val id = pushId() ?: return Outcome.Retry

        return when (val result = call({ api.putDevice(PutDeviceRequest(id, lang(), appVersion)) }) { }) {
            is ApiResult.Success -> Outcome.Done
            is ApiResult.Failure -> when (result.error) {
                ApiError.Network, is ApiError.TooManyRequests, is ApiError.Server -> Outcome.Retry
                ApiError.BadRequest, ApiError.Unauthorized, ApiError.Forbidden, ApiError.Outdated, ApiError.DeletionPending -> Outcome.Done
            }
        }
    }
}
