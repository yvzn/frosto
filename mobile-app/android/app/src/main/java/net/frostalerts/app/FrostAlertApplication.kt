package net.frostalerts.app

import android.app.Application
import android.os.SystemClock
import androidx.appcompat.app.AppCompatDelegate
import java.util.Locale
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import net.frostalerts.app.data.AuthRepository
import net.frostalerts.app.data.BackendWarmUp
import net.frostalerts.app.data.DeviceRepository
import net.frostalerts.app.data.LocationsRepository
import net.frostalerts.app.data.api.ApiClient
import net.frostalerts.app.data.api.ApiResult
import net.frostalerts.app.data.api.call
import net.frostalerts.app.data.langOf
import net.frostalerts.app.data.session.SessionStore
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
class AppContainer(app: Application) {
    private val appScope = CoroutineScope(SupervisorJob() + Dispatchers.Default)

    val session = SessionStore(app, appScope)

    private val api = ApiClient.create(
        tokenProvider = session::currentToken,
        onUnauthorized = session::signOutAsync,
    )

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
            pushInstallation.unregister()
        }
    }

    /** The language the app is displayed in: the per-app choice if any, else the system one. */
    private fun currentLocale(): Locale =
        AppCompatDelegate.getApplicationLocales()[0] ?: Locale.getDefault()
}
