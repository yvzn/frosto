package net.frostalerts.app.data.session

import android.content.Context
import android.util.Base64
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.booleanPreferencesKey
import androidx.datastore.preferences.core.edit
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.datastore.preferences.preferencesDataStore
import java.util.UUID
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.launch
import net.frostalerts.app.push.FrostAlertsState

sealed interface SessionState {
    data object Loading : SessionState
    data object SignedOut : SessionState
    data class SignedIn(val email: String) : SessionState
}

/** Why the user was signed out without asking for it: the welcome screen tells them. */
enum class SignOutReason {
    /** The server rejected the session: account deleted from another phone, or request processed by the admin. */
    SessionRejected,

    /** The user deleted their account on this phone. */
    AccountDeleted,
}

private val Context.sessionDataStore by preferencesDataStore(name = "session")

/**
 * Device session (spec 6.4): the email, the device token (encrypted, see [TokenCipher])
 * and the `installId`, created on first launch and kept until uninstall.
 * Also what the app remembers about notifications on this phone.
 */
class SessionStore internal constructor(
    context: Context,
    private val scope: CoroutineScope,
    private val cipher: TokenCipher = TokenCipher(),
) {
    private val dataStore = context.applicationContext.sessionDataStore

    private val _state = MutableStateFlow<SessionState>(SessionState.Loading)
    val state: StateFlow<SessionState> = _state.asStateFlow()

    @Volatile
    private var token: String? = null

    init {
        scope.launch { load() }
    }

    /** Device token for authenticated calls; null when signed out. */
    fun currentToken(): String? = token

    suspend fun installId(): String {
        dataStore.data.first()[INSTALL_ID]?.let { return it }
        var id = ""
        dataStore.edit { prefs ->
            id = prefs[INSTALL_ID] ?: UUID.randomUUID().toString().also { prefs[INSTALL_ID] = it }
        }
        return id
    }

    suspend fun signIn(email: String, deviceToken: String) {
        val encrypted = cipher.encrypt(deviceToken.toByteArray(Charsets.UTF_8))
        dataStore.edit { prefs ->
            prefs[EMAIL] = email
            prefs[TOKEN] = Base64.encodeToString(encrypted, Base64.NO_WRAP)
            prefs.remove(SIGN_OUT_REASON)
        }
        token = deviceToken
        _state.value = SessionState.SignedIn(email)
    }

    /** Waits for the session to be loaded: for background work, which can run just after the app starts. */
    suspend fun isSignedIn(): Boolean = state.first { it != SessionState.Loading } is SessionState.SignedIn

    /** True once the user has answered the notification permission screen. Kept after logout. */
    val notificationsAsked: Flow<Boolean> = dataStore.data.map { it[NOTIFICATIONS_ASKED] == true }

    suspend fun setNotificationsAsked() {
        dataStore.edit { it[NOTIFICATIONS_ASKED] = true }
    }

    /** State of the frost alerts when the user dismissed the Home banner about them; null when not dismissed. Kept after logout. */
    val notificationsBannerDismissedFor: Flow<FrostAlertsState?> = dataStore.data.map { prefs ->
        prefs[BANNER_DISMISSED_FOR]?.let { name -> FrostAlertsState.entries.find { it.name == name } }
    }

    /** Null shows the banner again the next time the alerts are off. */
    suspend fun setNotificationsBannerDismissedFor(state: FrostAlertsState?) {
        dataStore.edit { prefs ->
            if (state == null) prefs.remove(BANNER_DISMISSED_FOR) else prefs[BANNER_DISMISSED_FOR] = state.name
        }
    }

    /** Language the app was last displayed in: the per-app language cannot be read in the background. */
    suspend fun displayedLang(): String? = dataStore.data.first()[DISPLAYED_LANG]

    suspend fun setDisplayedLang(lang: String) {
        dataStore.edit { it[DISPLAYED_LANG] = lang }
    }

    /**
     * Shows the welcome screen right away, once: false when the session has already ended.
     * The token is kept until [signOut], for a last call to the server.
     */
    fun end(): Boolean {
        val current = _state.value
        return current is SessionState.SignedIn && _state.compareAndSet(current, SessionState.SignedOut)
    }

    /** Clears the email and the token. [reason], if any, is kept until the next sign-in or [clearSignOutReason]. */
    suspend fun signOut(reason: SignOutReason? = null) {
        token = null
        _state.value = SessionState.SignedOut
        dataStore.edit { prefs ->
            prefs.remove(EMAIL)
            prefs.remove(TOKEN)
            if (reason != null) prefs[SIGN_OUT_REASON] = reason.name
        }
    }

    /** Kept on disk: the session can be rejected in the background, while the app is closed. */
    val signOutReason: Flow<SignOutReason?> = dataStore.data.map { prefs ->
        prefs[SIGN_OUT_REASON]?.let { name -> SignOutReason.entries.find { it.name == name } }
    }

    suspend fun clearSignOutReason() {
        dataStore.edit { it.remove(SIGN_OUT_REASON) }
    }

    private suspend fun load() {
        val prefs: Preferences = dataStore.data.first()
        val email = prefs[EMAIL]
        val stored = prefs[TOKEN]
        val decrypted = if (email != null && stored != null) {
            runCatching {
                String(cipher.decrypt(Base64.decode(stored, Base64.NO_WRAP)), Charsets.UTF_8)
            }.getOrNull()
        } else {
            null
        }

        if (email != null && decrypted != null) {
            token = decrypted
            _state.value = SessionState.SignedIn(email)
        } else {
            if (stored != null) {
                // Key lost (restored data, Keystore reset): the session cannot be used anymore
                runCatching { cipher.deleteKey() }
            }
            signOut()
        }
    }

    private companion object {
        val INSTALL_ID = stringPreferencesKey("install_id")
        val EMAIL = stringPreferencesKey("email")
        val TOKEN = stringPreferencesKey("device_token")
        val NOTIFICATIONS_ASKED = booleanPreferencesKey("notifications_asked")
        val DISPLAYED_LANG = stringPreferencesKey("displayed_lang")
        val SIGN_OUT_REASON = stringPreferencesKey("sign_out_reason")
        val BANNER_DISMISSED_FOR = stringPreferencesKey("notifications_banner_dismissed_for")
    }
}
