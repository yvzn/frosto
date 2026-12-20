package net.frostalerts.app.data

import net.frostalerts.app.data.api.ApiError
import net.frostalerts.app.data.api.ApiResult
import net.frostalerts.app.data.api.AuthCodeRequest
import net.frostalerts.app.data.api.AuthVerifyRequest
import net.frostalerts.app.data.api.MobileApi
import net.frostalerts.app.data.api.call
import net.frostalerts.app.data.session.SessionStore

class AuthRepository(
    private val api: MobileApi,
    private val session: SessionStore,
    private val currentLang: () -> String,
) {
    /** `POST /auth/code`. The server answers `202` whether or not the email is known. */
    suspend fun requestCode(email: String): ApiResult<Unit> =
        call({ api.requestCode(AuthCodeRequest(email, currentLang(), userConsent = true)) }) { }

    /** `POST /auth/verify`, then stores the session. */
    suspend fun verify(email: String, code: String): ApiResult<Unit> {
        val installId = session.installId()
        val result = call({ api.verify(AuthVerifyRequest(email, code, installId)) }) { it?.deviceToken }
        return when (result) {
            is ApiResult.Success -> {
                val token = result.value
                if (token.isNullOrEmpty()) {
                    ApiResult.Failure(ApiError.Server(200))
                } else {
                    session.signIn(email, token)
                    ApiResult.Success(Unit)
                }
            }
            is ApiResult.Failure -> result
        }
    }

    /** `DELETE /me/device` (best effort: offline logout still clears the phone), then clears local data. */
    suspend fun logout() {
        session.end()
        call({ api.deleteDevice() }) { }
        session.signOut()
    }

    /** `DELETE /me`. The caller clears the phone: on success, and on `401` (already deleted from another phone). */
    suspend fun deleteAccount(): ApiResult<Unit> = call({ api.deleteAccount() }) { }
}
