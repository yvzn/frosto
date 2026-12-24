package net.frostalerts.app.ui

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import kotlinx.coroutines.flow.StateFlow
import net.frostalerts.app.AppContainer
import net.frostalerts.app.data.session.SessionState
import net.frostalerts.app.push.NotificationTarget
import net.frostalerts.app.push.Notifications
import net.frostalerts.app.ui.home.HomeNavHost
import net.frostalerts.app.ui.notifications.NotificationPermissionScreen
import net.frostalerts.app.ui.onboarding.OnboardingNavHost
import net.frostalerts.app.ui.update.UpdateRequiredScreen

/**
 * Picks the part of the app from the session: when it is cleared (logout, `401`, account deletion),
 * the user is back on the welcome screen (spec 6.4), which says why when they did not log out themselves.
 */
@Composable
fun AppRoot(container: AppContainer, notificationToOpen: StateFlow<NotificationTarget?>, onNotificationOpened: () -> Unit) {
    val state by container.session.state.collectAsStateWithLifecycle()
    val updateRequired by container.updateRequired.collectAsStateWithLifecycle()

    Surface(modifier = Modifier.fillMaxSize(), color = MaterialTheme.colorScheme.background) {
        if (updateRequired) {
            // Whatever the screen: no other call can work with this version
            UpdateRequiredScreen()
            return@Surface
        }
        when (val s = state) {
            SessionState.Loading -> Box(Modifier.fillMaxSize())
            SessionState.SignedOut -> {
                val signOutReason by container.session.signOutReason.collectAsStateWithLifecycle(initialValue = null)
                OnboardingNavHost(
                    container.auth,
                    signOutReason = signOutReason,
                    onStart = container::clearSignOutReason,
                    wakeUpBackend = container.backend::wakeUp,
                )
            }
            is SessionState.SignedIn -> SignedIn(s.email, container, notificationToOpen, onNotificationOpened)
        }
    }
}

/** The notification permission first, once (spec 3.1), then the locations. */
@Composable
private fun SignedIn(
    email: String,
    container: AppContainer,
    notificationToOpen: StateFlow<NotificationTarget?>,
    onNotificationOpened: () -> Unit,
) {
    LaunchedEffect(email) { container.registerDevice() }

    val context = LocalContext.current
    // Null until it is read: no screen must flash
    val asked by container.session.notificationsAsked.collectAsStateWithLifecycle(initialValue = null)
    val notification by notificationToOpen.collectAsStateWithLifecycle()

    when {
        asked == null -> Box(Modifier.fillMaxSize())
        asked == false && !Notifications.hasPermission(context) ->
            NotificationPermissionScreen(onDone = container::onNotificationsAsked)
        else -> HomeNavHost(
            email = email,
            locations = container.locations,
            notificationToOpen = notification,
            onNotificationOpened = onNotificationOpened,
            notificationsBannerDismissedFor = container.session.notificationsBannerDismissedFor,
            onNotificationsBannerDismissed = container::setNotificationsBannerDismissedFor,
            onLogout = container::logout,
            onDeleteAccount = container::deleteAccount,
        )
    }
}
