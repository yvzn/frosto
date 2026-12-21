package net.frostalerts.app.ui.home

import android.os.SystemClock
import androidx.lifecycle.ViewModel
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import net.frostalerts.app.data.LocationsRepository
import net.frostalerts.app.data.api.ApiError
import net.frostalerts.app.data.api.ApiResult
import net.frostalerts.app.data.api.Forecast
import net.frostalerts.app.data.api.LocationSummary
import net.frostalerts.app.data.api.LocationsResponse
import net.frostalerts.app.data.api.PendingSignUp

data class HomeState(
    val content: HomeContent = HomeContent.Loading,
    val refreshing: Boolean = false,
    /** Shown once in a snackbar, then cleared by [HomeViewModel.onMessageShown]. */
    val message: HomeMessage? = null,
)

/** Something to tell the user without moving what is on screen. */
sealed interface HomeMessage {
    /** The last refresh failed: [HomeState.content] is the previous one. */
    data class RefreshFailed(val error: ApiError) : HomeMessage

    /** The location on screen was removed or disabled: the user is back on the list. */
    data object LocationGone : HomeMessage
}

/** What the user sees once signed in (spec 3.1, step 7). */
sealed interface HomeContent {
    data object Loading : HomeContent
    data class Failed(val error: ApiError) : HomeContent

    /** Existing user. They can also have [pending] signups. */
    data class Locations(val items: List<LocationItem>, val pending: List<PendingSignUp>) : HomeContent

    /** Only pending signups. */
    data class Pending(val signUps: List<PendingSignUp>) : HomeContent

    /** New user. */
    data object NoLocation : HomeContent
}

data class LocationItem(val location: LocationSummary, val forecast: ForecastState = ForecastState.Loading)

sealed interface ForecastState {
    data object Loading : ForecastState
    data class Failed(val error: ApiError) : ForecastState
    data class Loaded(val days: List<Forecast>) : ForecastState
}

/** An active location comes first, then a pending signup, else the user is new (spec 3.1). */
internal fun contentOf(response: LocationsResponse): HomeContent = when {
    response.locations.isNotEmpty() -> HomeContent.Locations(response.locations.map { LocationItem(it) }, response.pending)
    response.pending.isNotEmpty() -> HomeContent.Pending(response.pending)
    else -> HomeContent.NoLocation
}

/**
 * Shared by the locations and detail screens.
 *
 * @param now monotonic clock, in milliseconds
 */
class HomeViewModel(
    private val repository: LocationsRepository,
    private val now: () -> Long = SystemClock::elapsedRealtime,
    private val scope: CoroutineScope = CoroutineScope(SupervisorJob() + Dispatchers.Main.immediate),
) : ViewModel(scope) {
    private val _state = MutableStateFlow(HomeState())
    val state: StateFlow<HomeState> = _state.asStateFlow()

    private var refreshJob: Job? = null

    /** Time of the last refresh where everything was loaded. Null when a forecast failed since: it must be loaded again. */
    private var lastLoaded: Long? = null

    /** When a screen becomes visible: the forecast of yesterday must not stay on screen. */
    fun refreshIfStale() {
        if (lastLoaded?.let { now() - it < MAX_AGE_MS } != true) refresh()
    }

    fun refresh() {
        if (refreshJob?.isActive == true) return
        refreshJob = scope.launch {
            // An old failure must not be shown again for this attempt
            _state.update {
                it.copy(
                    refreshing = it.content != HomeContent.Loading,
                    message = it.message.takeUnless { m -> m is HomeMessage.RefreshFailed },
                )
            }
            when (val result = repository.locations()) {
                is ApiResult.Success -> {
                    _state.update {
                        it.copy(content = contentOf(result.value).withForecastsOf(it.content))
                    }
                    lastLoaded = if (loadForecasts(result.value.locations)) now() else null
                }
                is ApiResult.Failure -> _state.update {
                    when (it.content) {
                        HomeContent.Loading, is HomeContent.Failed -> it.copy(content = HomeContent.Failed(result.error))
                        else -> it.copy(message = HomeMessage.RefreshFailed(result.error))
                    }
                }
            }
            _state.update { it.copy(refreshing = false) }
        }
    }

    fun onLocationGone() = _state.update { it.copy(message = HomeMessage.LocationGone) }

    fun onMessageShown(message: HomeMessage) = _state.update { if (it.message == message) it.copy(message = null) else it }

    /** Each forecast is shown as soon as it is received. Returns false when at least one failed. */
    private suspend fun loadForecasts(locations: List<LocationSummary>): Boolean = coroutineScope {
        locations
            .map { location ->
                async {
                    val result = repository.forecasts(location.id)
                    setForecast(
                        location.id,
                        when (result) {
                            is ApiResult.Success -> ForecastState.Loaded(result.value)
                            is ApiResult.Failure -> ForecastState.Failed(result.error)
                        },
                    )
                    result is ApiResult.Success
                }
            }
            .awaitAll()
            .all { it }
    }

    private fun setForecast(locationId: String, forecast: ForecastState) = _state.update { state ->
        val content = state.content as? HomeContent.Locations ?: return@update state
        state.copy(
            content = content.copy(
                items = content.items.map { if (it.location.id == locationId) it.copy(forecast = forecast) else it },
            ),
        )
    }

    /** Keeps the forecasts already on screen until the new ones are received. */
    private fun HomeContent.withForecastsOf(previous: HomeContent): HomeContent {
        if (this !is HomeContent.Locations || previous !is HomeContent.Locations) return this
        val loaded = previous.items.filter { it.forecast is ForecastState.Loaded }.associateBy { it.location.id }
        return copy(items = items.map { it.copy(forecast = loaded[it.location.id]?.forecast ?: it.forecast) })
    }

    companion object {
        const val MAX_AGE_MS = 30 * 60_000L
    }
}
