package net.frostalerts.app.ui.theme

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.ReadOnlyComposable

/** Website colors only: no dynamic (wallpaper) color. Light or dark follows the system (spec 6.7). */
@Composable
fun FrostAlertTheme(
    darkTheme: Boolean = isSystemInDarkTheme(),
    content: @Composable () -> Unit,
) {
    CompositionLocalProvider(LocalFrostColors provides if (darkTheme) DarkFrostColors else LightFrostColors) {
        MaterialTheme(
            colorScheme = if (darkTheme) DarkColors else LightColors,
            typography = AppTypography,
            shapes = AppShapes,
            content = content,
        )
    }
}

/** The website colors that are not in [MaterialTheme.colorScheme]. */
val MaterialTheme.frostColors: FrostColors
    @Composable @ReadOnlyComposable get() = LocalFrostColors.current
