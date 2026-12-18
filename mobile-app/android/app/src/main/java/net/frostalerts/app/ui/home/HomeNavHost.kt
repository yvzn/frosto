package net.frostalerts.app.ui.home

import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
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
import kotlinx.serialization.Serializable
import net.frostalerts.app.data.LocationsRepository
import net.frostalerts.app.ui.settings.SettingsScreen

@Serializable private data object HomeRoute
@Serializable private data class LocationRoute(val id: String)
@Serializable private data object SettingsRoute

/**
 * Signed-in part of the app: locations (or pending, or no location), then detail or settings (spec 6.2).
 *
 * @param locationToOpen location of the notification the user has just opened
 */
@Composable
fun HomeNavHost(
    email: String,
    locations: LocationsRepository,
    locationToOpen: String?,
    onLocationOpened: () -> Unit,
    onLogout: () -> Unit,
) {
    val navController = rememberNavController()
    val goHome: () -> Unit = { navController.popBackStack(HomeRoute, inclusive = false) }

    NavHost(navController = navController, startDestination = HomeRoute) {
        composable<HomeRoute> { entry ->
            val viewModel = homeViewModel(entry, locations)
            val state by viewModel.state.collectAsStateWithLifecycle()
            HomeScreen(
                state = state,
                email = email,
                onRefresh = viewModel::refresh,
                onOpenLocation = { id -> navController.navigate(LocationRoute(id)) { launchSingleTop = true } },
                onOpenSettings = { navController.navigate(SettingsRoute) { launchSingleTop = true } },
            )
        }
        composable<LocationRoute> { entry ->
            val home = remember(entry) { navController.getBackStackEntry(HomeRoute) }
            val viewModel = homeViewModel(home, locations)
            val state by viewModel.state.collectAsStateWithLifecycle()
            val id = entry.toRoute<LocationRoute>().id
            val item = (state.content as? HomeContent.Locations)?.items?.find { it.location.id == id }

            // Removed or disabled since the list was loaded
            val gone = item == null && state.content != HomeContent.Loading && state.content !is HomeContent.Failed
            LaunchedEffect(gone) { if (gone) goHome() }

            LocationScreen(state = state, item = item, onRefresh = viewModel::refresh, onBack = goHome)
        }
        composable<SettingsRoute> {
            SettingsScreen(email = email, onBack = goHome, onLogout = onLogout)
        }
    }

    // After NavHost, which sets the graph. A location the user no longer has goes back to the list.
    LaunchedEffect(locationToOpen) {
        if (locationToOpen != null) {
            navController.navigate(LocationRoute(locationToOpen)) { popUpTo(HomeRoute) }
            onLocationOpened()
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
