package net.frostalerts.app.ui.home

import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.ui.platform.LocalConfiguration
import androidx.lifecycle.compose.LifecycleStartEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import androidx.lifecycle.viewmodel.initializer
import androidx.lifecycle.viewmodel.viewModelFactory
import androidx.navigation.NavBackStackEntry
import androidx.navigation.compose.NavHost
import androidx.navigation.compose.composable
import androidx.navigation.compose.rememberNavController
import androidx.navigation.toRoute
import java.util.Locale
import kotlinx.coroutines.flow.Flow
import kotlinx.serialization.Serializable
import net.frostalerts.app.data.LocationsRepository
import net.frostalerts.app.data.api.ApiResult
import net.frostalerts.app.push.FrostAlertsState
import net.frostalerts.app.push.NotificationTarget
import net.frostalerts.app.ui.settings.DeleteAccountScreen
import net.frostalerts.app.ui.settings.SettingsScreen

@Serializable private data object HomeRoute
@Serializable private data class LocationRoute(val id: String)
@Serializable private data object SignUpRoute
@Serializable private data object SettingsRoute
@Serializable private data object DeleteAccountRoute

/**
 * Signed-in part of the app: locations (or pending, or no location), then detail, signup or settings,
 * and from settings the account deletion (spec 6.2).
 *
 * @param notificationToOpen notification the user has just opened
 */
@Composable
fun HomeNavHost(
    email: String,
    locations: LocationsRepository,
    notificationToOpen: NotificationTarget?,
    onNotificationOpened: () -> Unit,
    notificationsBannerDismissedFor: Flow<FrostAlertsState?>,
    onNotificationsBannerDismissed: (FrostAlertsState?) -> Unit,
    onLogout: () -> Unit,
    onDeleteAccount: suspend () -> ApiResult<Unit>,
) {
    val navController = rememberNavController()
    val goHome: () -> Unit = { navController.popBackStack(HomeRoute, inclusive = false) }

    NavHost(navController = navController, startDestination = HomeRoute) {
        composable<HomeRoute> { entry ->
            val viewModel = homeViewModel(entry, locations)
            val state by viewModel.state.collectAsStateWithLifecycle()
            val dismissedFor by notificationsBannerDismissedFor.collectAsStateWithLifecycle(initialValue = null)
            val (showBanner, dismissBanner) = notificationsBanner(dismissedFor, onNotificationsBannerDismissed)
            HomeScreen(
                state = state,
                email = email,
                onRefresh = viewModel::refresh,
                onOpenLocation = { id -> navController.navigate(LocationRoute(id)) { launchSingleTop = true } },
                onSignUp = { navController.navigate(SignUpRoute) { launchSingleTop = true } },
                onOpenSettings = { navController.navigate(SettingsRoute) { launchSingleTop = true } },
                showNotificationsBanner = showBanner,
                onDismissNotificationsBanner = dismissBanner,
                onMessageShown = viewModel::onMessageShown,
            )

            // Signup validated: the new location must show now, not at the next refresh
            LaunchedEffect(notificationToOpen) {
                if (notificationToOpen == NotificationTarget.Locations) {
                    viewModel.refresh()
                    onNotificationOpened()
                }
            }
        }
        composable<LocationRoute> { entry ->
            val home = remember(entry) { navController.getBackStackEntry(HomeRoute) }
            val viewModel = homeViewModel(home, locations)
            val state by viewModel.state.collectAsStateWithLifecycle()
            val id = entry.toRoute<LocationRoute>().id
            val item = (state.content as? HomeContent.Locations)?.items?.find { it.location.id == id }

            // Removed or disabled since the list was loaded: the list says why the user is back there
            val gone = item == null && state.content != HomeContent.Loading && state.content !is HomeContent.Failed
            LaunchedEffect(gone) {
                if (gone) {
                    viewModel.onLocationGone()
                    goHome()
                }
            }

            LocationScreen(
                state = state,
                item = item,
                onRefresh = viewModel::refresh,
                onBack = goHome,
                onMessageShown = viewModel::onMessageShown,
            )
        }
        composable<SignUpRoute> { entry ->
            val home = remember(entry) { navController.getBackStackEntry(HomeRoute) }
            val homeViewModel = homeViewModel(home, locations)
            val viewModel = signUpViewModel(locations)
            val state by viewModel.state.collectAsStateWithLifecycle()
            SignUpScreen(
                state = state,
                email = email,
                onCityChange = viewModel::onCityChange,
                onZipCodeChange = viewModel::onZipCodeChange,
                onCountryChange = viewModel::onCountryChange,
                onFahrenheitChange = viewModel::onFahrenheitChange,
                // The list then shows the request as pending
                onSubmit = { viewModel.submit { homeViewModel.refresh(); goHome() } },
                onBack = goHome,
            )
        }
        composable<SettingsRoute> {
            SettingsScreen(
                email = email,
                onBack = goHome,
                onLogout = onLogout,
                onDeleteAccount = { navController.navigate(DeleteAccountRoute) { launchSingleTop = true } },
            )
        }
        composable<DeleteAccountRoute> {
            DeleteAccountScreen(onBack = { navController.popBackStack() }, onDelete = onDeleteAccount)
        }
    }

    // After NavHost, which sets the graph. A location the user no longer has goes back to the list.
    LaunchedEffect(notificationToOpen) {
        when (notificationToOpen) {
            is NotificationTarget.Location -> {
                navController.navigate(LocationRoute(notificationToOpen.id)) { popUpTo(HomeRoute) }
                onNotificationOpened()
            }
            // Cleared by the list once it has refreshed
            NotificationTarget.Locations -> goHome()
            null -> Unit
        }
    }
}

/**
 * Kept in the [home] entry, not in the activity: each sign-in has its own, so the next user
 * never sees the locations of the previous one.
 */
@Composable
private fun homeViewModel(home: NavBackStackEntry, locations: LocationsRepository): HomeViewModel {
    val viewModel: HomeViewModel = viewModel(
        viewModelStoreOwner = home,
        factory = viewModelFactory { initializer { HomeViewModel(locations) } },
    )
    LifecycleStartEffect(viewModel) {
        viewModel.refreshIfStale()
        onStopOrDispose { }
    }
    return viewModel
}

/** Prefilled with the country of the phone, in the language of the app, and its usual temperature unit. */
@Composable
private fun signUpViewModel(locations: LocationsRepository): SignUpViewModel {
    val appLocale = LocalConfiguration.current.locales[0]
    return viewModel(
        factory = viewModelFactory {
            initializer {
                val region = appLocale.country.ifEmpty { Locale.getDefault().country }
                SignUpViewModel(
                    repository = locations,
                    defaultCountry = if (region.isEmpty()) "" else Locale("", region).getDisplayCountry(appLocale),
                    defaultFahrenheit = region in FAHRENHEIT_REGIONS,
                )
            }
        },
    )
}

/** Countries that use °F for the weather. */
private val FAHRENHEIT_REGIONS = setOf("US", "BS", "BZ", "KY", "LR", "PW", "FM", "MH")
