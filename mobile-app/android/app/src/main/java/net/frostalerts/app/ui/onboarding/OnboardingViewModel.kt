package net.frostalerts.app.ui.onboarding

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import net.frostalerts.app.data.AuthRepository
import net.frostalerts.app.data.api.ApiError
import net.frostalerts.app.data.api.ApiResult
import net.frostalerts.app.data.isPlausibleEmail
import net.frostalerts.app.data.isWellFormedCode
import net.frostalerts.app.data.normalizeEmail
import net.frostalerts.app.data.sanitizeCode

data class OnboardingState(
    val email: String = "",
    val consent: Boolean = false,
    val emailInvalid: Boolean = false,
    val consentMissing: Boolean = false,
    /** Email the last code was sent to, shown on the code screen. */
    val sentTo: String = "",
    val code: String = "",
    val codeInvalid: Boolean = false,
    val busy: Boolean = false,
    /** [busy] because of "Send a new code", not "Confirm": the confirm button shows no spinner. */
    val resending: Boolean = false,
    val error: ApiError? = null,
    val resendSeconds: Int = 0,
    val resent: Boolean = false,
)

class OnboardingViewModel(private val auth: AuthRepository) : ViewModel() {
    private val _state = MutableStateFlow(OnboardingState())
    val state: StateFlow<OnboardingState> = _state.asStateFlow()

    private var countdown: Job? = null

    fun onEmailChange(value: String) = _state.update { it.copy(email = value, emailInvalid = false, error = null) }

    fun onConsentChange(value: Boolean) = _state.update { it.copy(consent = value, consentMissing = false) }

    fun onCodeChange(value: String) = _state.update { it.copy(code = sanitizeCode(value), codeInvalid = false, error = null) }

    /** Keypad digit typed on a hardware keyboard: appended to the current code, not to a stale copy. */
    fun appendCodeDigit(digit: Char) = _state.update { it.copy(code = sanitizeCode(it.code + digit), codeInvalid = false, error = null) }

    /** Sends the code; calls [onSent] to go to the code screen. */
    fun sendCode(onSent: () -> Unit) {
        val current = _state.value
        if (current.busy) return
        val emailOk = isPlausibleEmail(current.email)
        if (!emailOk || !current.consent) {
            _state.update { it.copy(emailInvalid = !emailOk, consentMissing = !current.consent) }
            return
        }

        val email = normalizeEmail(current.email)
        viewModelScope.launch {
            _state.update { it.copy(busy = true, error = null) }
            when (val result = auth.requestCode(email)) {
                is ApiResult.Success -> {
                    _state.update { it.copy(busy = false, sentTo = email, code = "", codeInvalid = false, resent = false) }
                    startCountdown()
                    onSent()
                }
                is ApiResult.Failure -> _state.update {
                    it.copy(busy = false, emailInvalid = result.error == ApiError.BadRequest, error = result.error.takeUnless { e -> e == ApiError.BadRequest })
                }
            }
        }
    }

    fun resendCode() {
        val current = _state.value
        if (current.busy || current.resendSeconds > 0 || current.sentTo.isEmpty()) return
        viewModelScope.launch {
            _state.update { it.copy(busy = true, resending = true, error = null, codeInvalid = false, resent = false) }
            when (val result = auth.requestCode(current.sentTo)) {
                is ApiResult.Success -> {
                    _state.update { it.copy(busy = false, resending = false, code = "", codeInvalid = false, resent = true) }
                    startCountdown()
                }
                is ApiResult.Failure -> _state.update { it.copy(busy = false, resending = false, error = result.error) }
            }
        }
    }

    /** On success the session changes and the app leaves onboarding by itself. */
    fun verify() {
        val current = _state.value
        if (current.busy) return
        if (!isWellFormedCode(current.code)) {
            _state.update { it.copy(codeInvalid = true) }
            return
        }
        viewModelScope.launch {
            // A new attempt clears every message of the previous one: never two errors at once
            _state.update { it.copy(busy = true, error = null, codeInvalid = false, resent = false) }
            when (val result = auth.verify(current.sentTo, current.code)) {
                is ApiResult.Success -> _state.update { it.copy(busy = false) }
                is ApiResult.Failure -> {
                    // Deletion pending: the code is used up, the screen only offers to go back to the email
                    if (result.error == ApiError.DeletionPending) countdown?.cancel()
                    _state.update {
                        when (result.error) {
                            ApiError.BadRequest -> it.copy(busy = false, codeInvalid = true)
                            ApiError.DeletionPending -> it.copy(busy = false, code = "", error = result.error, resendSeconds = 0)
                            else -> it.copy(busy = false, error = result.error)
                        }
                    }
                }
            }
        }
    }

    fun changeEmail() {
        countdown?.cancel()
        _state.update { it.copy(code = "", codeInvalid = false, error = null, resendSeconds = 0, resent = false) }
    }

    private fun startCountdown() {
        countdown?.cancel()
        countdown = viewModelScope.launch {
            for (seconds in RESEND_DELAY_SECONDS downTo 0) {
                _state.update { it.copy(resendSeconds = seconds) }
                if (seconds > 0) delay(1_000)
            }
        }
    }

    companion object {
        const val RESEND_DELAY_SECONDS = 60
    }
}
