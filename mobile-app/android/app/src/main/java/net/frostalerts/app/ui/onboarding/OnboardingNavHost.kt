package net.frostalerts.app.ui.onboarding

import androidx.compose.runtime.Composable
import androidx.lifecycle.viewmodel.compose.viewModel
import androidx.lifecycle.viewmodel.initializer
import androidx.lifecycle.viewmodel.viewModelFactory
import androidx.navigation.compose.NavHost
import androidx.navigation.compose.composable
import androidx.navigation.compose.rememberNavController
import kotlinx.serialization.Serializable
import net.frostalerts.app.data.AuthRepository
import net.frostalerts.app.data.session.SignOutReason

@Serializable private data object WelcomeRoute
@Serializable private data object EmailRoute
@Serializable private data object CodeRoute

/** Welcome → Email → Code (spec 6.2, screens 1 to 3). */
@Composable
fun OnboardingNavHost(
    auth: AuthRepository,
    signOutReason: SignOutReason?,
    onStart: () -> Unit,
    wakeUpBackend: () -> Unit,
) {
    val navController = rememberNavController()
    // Shared by the three screens: the code screen needs the email typed on the previous one
    val viewModel: OnboardingViewModel = viewModel(
        factory = viewModelFactory { initializer { OnboardingViewModel(auth) } }
    )

    NavHost(navController = navController, startDestination = WelcomeRoute) {
        composable<WelcomeRoute> {
            WelcomeScreen(
                signOutReason = signOutReason,
                onStart = {
                    // Ready by the time the email is typed
                    wakeUpBackend()
                    // Said once is enough
                    onStart()
                    navController.navigate(EmailRoute)
                },
            )
        }
        composable<EmailRoute> {
            EmailScreen(
                viewModel = viewModel,
                onCodeSent = {
                    navController.navigate(CodeRoute) { launchSingleTop = true }
                },
                onBack = { navController.popBackStack() },
            )
        }
        composable<CodeRoute> {
            CodeScreen(
                viewModel = viewModel,
                onChangeEmail = {
                    viewModel.changeEmail()
                    navController.popBackStack(EmailRoute, inclusive = false)
                },
                // Same as the system back: back to the email, as typed
                onBack = { navController.popBackStack() },
            )
        }
    }
}
