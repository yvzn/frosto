package net.frostalerts.app

import android.app.Application
import android.os.SystemClock
import androidx.appcompat.app.AppCompatDelegate
import java.util.Locale
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.async
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import net.frostalerts.app.data.AuthRepository
import net.frostalerts.app.data.BackendWarmUp
import net.frostalerts.app.data.DeviceRepository
import net.frostalerts.app.data.LocationsRepository
import net.frostalerts.app.data.api.ApiClient
import net.frostalerts.app.data.api.ApiResult
import net.frostalerts.app.data.api.call
import net.frostalerts.app.data.langOf
import net.frostalerts.app.data.api.ApiError
import net.frostalerts.app.data.integrity.PlayIntegrityTokens
import net.frostalerts.app.data.session.SessionState
import net.frostalerts.app.data.session.SessionStore
import net.frostalerts.app.data.session.SignOutReason
import net.frostalerts.app.push.FrostAlertsState
import net.frostalerts.app.push.Notifications
import net.frostalerts.app.push.PushInstallation
import net.frostalerts.app.push.PushRegistration

class FrostAlertApplication : Application() {
    lateinit var container: AppContainer
        private set

    override fun onCreate() {
        super.onCreate()
        container = AppContainer(this)
        Notifications.createChannels(this)
    }
}

/** Manual dependency container: the app is small enough not to need a DI framework. */
class AppContainer(private val app: Application) {
    private val appScope = CoroutineScope(SupervisorJob() + Dispatchers.Default)

    val session = SessionStore(app, appScope)

    /** Release builds only (spec 4.5): Play does not know the debug package. */
    private val integrity = if (!BuildConfig.DEBUG && BuildConfig.CLOUD_PROJECT_NUMBER > 0) {
        PlayIntegrityTokens(app, BuildConfig.CLOUD_PROJECT_NUMBER)
    } else {
        null
    }

    private val api = ApiClient.create(
        tokenProvider = session::currentToken,
        onUnauthorized = ::onSessionRejected,
        onOutdated = { _updateRequired.value = true },
        integrityTokens = integrity,
    )

    private val _updateRequired = MutableStateFlow(false)

    /** True once the server has refused this version of the app (`410`): only the update screen is shown. */
    val updateRequired: StateFlow<Boolean> = _updateRequired.asStateFlow()

    /** Dismissal of the Home banner about notifications, until the state of the alerts changes. */
    fun setNotificationsBannerDismissedFor(state: FrostAlertsState?) {
        appScope.launch { session.setNotificationsBannerDismissedFor(state) }
    }

    val auth = AuthRepository(api, session, currentLang = { langOf(currentLocale()) })

    val locations = LocationsRepository(api, currentLang = { langOf(currentLocale()) })

    val backend = BackendWarmUp(
        scope = appScope,
        ping = { call({ api.health() }) { } is ApiResult.Success },
        now = SystemClock::elapsedRealtime,
    )

    val pushInstallation = PushInstallation(app)

    val pushRegistration = PushRegistration(app)

    val device = DeviceRepository(
        api = api,
        appVersion = BuildConfig.VERSION_NAME,
        isSignedIn = session::isSignedIn,
        isPushAvailable = pushInstallation::isAvailable,
        pushId = pushInstallation::register,
        lang = { session.displayedLang() ?: langOf(currentLocale()) },
    )

    /** At launch and when the user comes back: starts what the first calls would otherwise wait for. */
    fun warmUp() {
        backend.wakeUp()
        integrity?.prepare()
    }

    /** When the signed-in part of the app is shown: after sign-in, at launch, and when the language changes. */
    fun registerDevice() {
        appScope.launch {
            session.setDisplayedLang(langOf(currentLocale()))
            pushRegistration.enqueue()
            pushRegistration.schedulePeriodicRefresh()
        }
    }

    fun onNotificationsAsked() {
        appScope.launch { session.setNotificationsAsked() }
    }

    /** In the app scope: leaving the screen must not stop it halfway. */
    fun logout() {
        appScope.launch {
            pushRegistration.cancel()
            auth.logout()
            clearPush()
        }
    }

    @Volatile
    private var deletingAccount = false

    /**
     * `DELETE /me` (spec 3.6), in the app scope. On success, the same cleanup as a logout, without the server call:
     * the server has already signed out every phone of the user.
     */
    suspend fun deleteAccount(): ApiResult<Unit> = appScope.async {
        deletingAccount = true
        try {
            // A refresh running meanwhile would get a 401 once the devices are deleted
            pushRegistration.cancel()
            val result = auth.deleteAccount()
            when {
                result is ApiResult.Success -> signOutAndClear(SignOutReason.AccountDeleted)
                // Already deleted from another phone, or processed by the admin
                result is ApiResult.Failure && result.error == ApiError.Unauthorized -> signOutAndClear(SignOutReason.SessionRejected)
                else -> {
                    pushRegistration.enqueue()
                    pushRegistration.schedulePeriodicRefresh()
                }
            }
            result
        } finally {
            deletingAccount = false
        }
    }.await()

    fun clearSignOutReason() {
        appScope.launch { session.clearSignOutReason() }
    }

    /**
     * `401` from mobile-api (spec 6.4): account deleted from another phone, or unsubscribe processed by the admin.
     * Same local cleanup as a logout, without the server call. From any thread: called by the HTTP client.
     */
    private fun onSessionRejected() {
        if (deletingAccount) return
        if (session.state.value is SessionState.SignedIn) {
            appScope.launch { signOutAndClear(SignOutReason.SessionRejected) }
        }
    }

    private suspend fun signOutAndClear(reason: SignOutReason) {
        // Once: several calls can be rejected at the same time
        if (!session.end() && reason == SignOutReason.SessionRejected) return
        pushRegistration.cancel()
        session.signOut(reason)
        clearPush()
    }

    /** This phone stops receiving pushes, and the notifications of the previous user go away. */
    private suspend fun clearPush() {
        Notifications.cancelAll(app)
        runCatching { pushInstallation.unregister() }
    }

    /** The language the app is displayed in: the per-app choice if any, else the system one. */
    private fun currentLocale(): Locale =
        AppCompatDelegate.getApplicationLocales()[0] ?: Locale.getDefault()
}
