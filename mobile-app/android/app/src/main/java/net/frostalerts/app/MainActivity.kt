package net.frostalerts.app

import android.content.Intent
import android.os.Bundle
import androidx.activity.enableEdgeToEdge
import androidx.appcompat.app.AppCompatActivity
import androidx.compose.ui.platform.ComposeView
import kotlinx.coroutines.flow.MutableStateFlow
import net.frostalerts.app.push.EXTRA_LOCATION_ID
import net.frostalerts.app.ui.AppRoot
import net.frostalerts.app.ui.theme.FrostAlertTheme

/** AppCompatActivity (not ComponentActivity) so that per-app languages also work below Android 13. */
class MainActivity : AppCompatActivity() {
    /** Location of the notification the user has just opened, until it is on screen. */
    private val locationToOpen = MutableStateFlow<String?>(null)

    override fun onCreate(savedInstanceState: Bundle?) {
        enableEdgeToEdge()
        super.onCreate(savedInstanceState)
        // Not when the activity is recreated, nor from the recent apps: the intent is then the old one
        if (savedInstanceState == null && intent.flags and Intent.FLAG_ACTIVITY_LAUNCHED_FROM_HISTORY == 0) {
            readLocationToOpen(intent)
        }
        val container = (application as FrostAlertApplication).container
        setContentView(
            ComposeView(this).apply {
                setContent {
                    FrostAlertTheme {
                        AppRoot(container, locationToOpen, onLocationOpened = { locationToOpen.value = null })
                    }
                }
            }
        )
    }

    /** The app was already open when the user opened the notification. */
    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        readLocationToOpen(intent)
    }

    private fun readLocationToOpen(intent: Intent) {
        intent.getStringExtra(EXTRA_LOCATION_ID)?.let { locationToOpen.value = it }
    }

    /** At launch, and when the user comes back (from their emails with the code, for example). */
    override fun onStart() {
        super.onStart()
        (application as FrostAlertApplication).container.backend.wakeUp()
    }
}
