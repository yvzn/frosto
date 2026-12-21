package net.frostalerts.app

import android.content.Intent
import android.graphics.Color
import android.os.Bundle
import androidx.activity.SystemBarStyle
import androidx.activity.enableEdgeToEdge
import androidx.appcompat.app.AppCompatActivity
import androidx.compose.ui.platform.ComposeView
import kotlinx.coroutines.flow.MutableStateFlow
import net.frostalerts.app.push.EXTRA_ACTIVATED
import net.frostalerts.app.push.EXTRA_LOCATION_ID
import net.frostalerts.app.push.NotificationTarget
import net.frostalerts.app.ui.AppRoot
import net.frostalerts.app.ui.theme.FrostAlertTheme

/** AppCompatActivity (not ComponentActivity) so that per-app languages also work below Android 13. */
class MainActivity : AppCompatActivity() {
    /** Notification the user has just opened, until what it shows is on screen. */
    private val notificationToOpen = MutableStateFlow<NotificationTarget?>(null)

    override fun onCreate(savedInstanceState: Bundle?) {
        // White status icons in both themes: every screen has the dark top bar under them
        enableEdgeToEdge(statusBarStyle = SystemBarStyle.dark(Color.TRANSPARENT))
        super.onCreate(savedInstanceState)
        // Not when the activity is recreated, nor from the recent apps: the intent is then the old one
        if (savedInstanceState == null && intent.flags and Intent.FLAG_ACTIVITY_LAUNCHED_FROM_HISTORY == 0) {
            readNotificationToOpen(intent)
        }
        val container = (application as FrostAlertApplication).container
        setContentView(
            ComposeView(this).apply {
                setContent {
                    FrostAlertTheme {
                        AppRoot(container, notificationToOpen, onNotificationOpened = { notificationToOpen.value = null })
                    }
                }
            }
        )
    }

    /** The app was already open when the user opened the notification. */
    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        readNotificationToOpen(intent)
    }

    private fun readNotificationToOpen(intent: Intent) {
        NotificationTarget.of(intent.getStringExtra(EXTRA_LOCATION_ID), intent.getStringExtra(EXTRA_ACTIVATED))
            ?.let { notificationToOpen.value = it }
    }

    /** At launch, and when the user comes back (from their emails with the code, for example). */
    override fun onStart() {
        super.onStart()
        (application as FrostAlertApplication).container.backend.wakeUp()
    }
}
