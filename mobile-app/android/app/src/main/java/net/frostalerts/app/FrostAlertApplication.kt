package net.frostalerts.app

import android.app.Application
import androidx.appcompat.app.AppCompatDelegate
import java.util.Locale
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.Dispatchers
import net.frostalerts.app.data.AuthRepository
import net.frostalerts.app.data.api.ApiClient
import net.frostalerts.app.data.langOf
import net.frostalerts.app.data.session.SessionStore

class FrostAlertApplication : Application() {
    lateinit var container: AppContainer
        private set

    override fun onCreate() {
        super.onCreate()
        container = AppContainer(this)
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

    /** The language the app is displayed in: the per-app choice if any, else the system one. */
    private fun currentLocale(): Locale =
        AppCompatDelegate.getApplicationLocales()[0] ?: Locale.getDefault()
}
