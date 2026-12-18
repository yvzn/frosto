package net.frostalerts.app.ui.home

import androidx.lifecycle.ViewModel
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import net.frostalerts.app.data.LocationsRepository
import net.frostalerts.app.data.api.ApiError
import net.frostalerts.app.data.api.ApiResult

/** Same limits as mobile-api: the server does the real validation. */
internal const val MAX_PLACE_LENGTH = 100
internal const val MAX_ZIP_CODE_LENGTH = 20

data class SignUpState(
    val city: String = "",
    val zipCode: String = "",
    val country: String = "",
    val fahrenheit: Boolean = false,
    /** Set once the user tried to send: no error before they had a chance to type. */
    val showErrors: Boolean = false,
    val busy: Boolean = false,
    val error: ApiError? = null,
) {
    val cityMissing get() = showErrors && city.isBlank()
    val countryMissing get() = showErrors && country.isBlank()
}

/**
 * Signup form of a new user (spec 3.3, screen 7). The email is the one of the session.
 *
 * @param defaultCountry country of the phone, in the language of the app
 */
class SignUpViewModel(
    private val repository: LocationsRepository,
    defaultCountry: String,
    defaultFahrenheit: Boolean,
    private val scope: CoroutineScope = CoroutineScope(SupervisorJob() + Dispatchers.Main.immediate),
) : ViewModel(scope) {
    private val _state = MutableStateFlow(SignUpState(country = defaultCountry, fahrenheit = defaultFahrenheit))
    val state: StateFlow<SignUpState> = _state.asStateFlow()

    fun onCityChange(value: String) = _state.update { it.copy(city = value.take(MAX_PLACE_LENGTH), error = null) }

    fun onZipCodeChange(value: String) = _state.update { it.copy(zipCode = value.take(MAX_ZIP_CODE_LENGTH), error = null) }

    fun onCountryChange(value: String) = _state.update { it.copy(country = value.take(MAX_PLACE_LENGTH), error = null) }

    fun onFahrenheitChange(value: Boolean) = _state.update { it.copy(fahrenheit = value) }

    /** Sends the request; calls [onSent] to show it as pending. */
    fun submit(onSent: () -> Unit) {
        val current = _state.value
        if (current.busy) return
        if (current.city.isBlank() || current.country.isBlank()) {
            _state.update { it.copy(showErrors = true) }
            return
        }

        scope.launch {
            _state.update { it.copy(busy = true, showErrors = true, error = null) }
            when (val result = repository.signUp(current.city, current.zipCode, current.country, current.fahrenheit)) {
                is ApiResult.Success -> {
                    _state.update { it.copy(busy = false) }
                    onSent()
                }
                is ApiResult.Failure -> _state.update { it.copy(busy = false, error = result.error) }
            }
        }
    }
}
