package net.frostalerts.app.data.session

import android.content.Context
import android.util.Base64
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.edit
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.datastore.preferences.preferencesDataStore
import java.util.UUID
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch

sealed interface SessionState {
    data object Loading : SessionState
    data object SignedOut : SessionState
    data class SignedIn(val email: String) : SessionState
}

private val Context.sessionDataStore by preferencesDataStore(name = "session")

/**
 * Device session (spec 6.4): the email, the device token (encrypted, see [TokenCipher])
 * and the `installId`, created on first launch and kept until uninstall.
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
        }
        token = deviceToken
        _state.value = SessionState.SignedIn(email)
    }

    /** Clears local data except the `installId`. */
    suspend fun signOut() {
        token = null
        _state.value = SessionState.SignedOut
        dataStore.edit { prefs ->
            prefs.remove(EMAIL)
            prefs.remove(TOKEN)
        }
    }

    /** For callbacks outside coroutines (401 from the HTTP client). */
    fun signOutAsync() {
        if (_state.value is SessionState.SignedIn) {
            scope.launch { signOut() }
        }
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
    }
}
