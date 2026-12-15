package net.frostalerts.app

import android.os.Bundle
import androidx.activity.enableEdgeToEdge
import androidx.appcompat.app.AppCompatActivity
import androidx.compose.ui.platform.ComposeView
import net.frostalerts.app.ui.AppRoot
import net.frostalerts.app.ui.theme.FrostAlertTheme

/** AppCompatActivity (not ComponentActivity) so that per-app languages also work below Android 13. */
class MainActivity : AppCompatActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        enableEdgeToEdge()
        super.onCreate(savedInstanceState)
        val container = (application as FrostAlertApplication).container
        setContentView(
            ComposeView(this).apply {
                setContent {
                    FrostAlertTheme {
                        AppRoot(container)
                    }
                }
            }
        )
    }

    /** At launch, and when the user comes back (from their emails with the code, for example). */
    override fun onStart() {
        super.onStart()
        (application as FrostAlertApplication).container.backend.wakeUp()
    }
}
