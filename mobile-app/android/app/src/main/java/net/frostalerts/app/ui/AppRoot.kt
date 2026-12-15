package net.frostalerts.app.ui

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import net.frostalerts.app.AppContainer
import net.frostalerts.app.data.session.SessionState
import net.frostalerts.app.ui.onboarding.OnboardingNavHost
import net.frostalerts.app.ui.signedin.SignedInScreen

/**
 * Picks the part of the app from the session: when it is cleared (logout, `401`),
 * the user is back on the welcome screen (spec 6.4).
 */
@Composable
fun AppRoot(container: AppContainer) {
    val state by container.session.state.collectAsStateWithLifecycle()

    Surface(modifier = Modifier.fillMaxSize(), color = MaterialTheme.colorScheme.background) {
        when (val s = state) {
            SessionState.Loading -> Box(Modifier.fillMaxSize())
            SessionState.SignedOut -> OnboardingNavHost(container.auth, wakeUpBackend = container.backend::wakeUp)
            is SessionState.SignedIn -> SignedInScreen(email = s.email, auth = container.auth)
        }
    }
}
