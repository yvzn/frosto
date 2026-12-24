package net.frostalerts.app.ui.theme

import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Immutable
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.graphics.Color

// Bootstrap 5.3 colors, like the website (mobile-app/ux-review/design-tokens.md, section 1).
// Light: Bootstrap's :root values. Dark: Bootstrap's own [data-bs-theme=dark] values.

internal val LightColors = lightColorScheme(
    primary = Color(0xFF0D6EFD), onPrimary = Color.White,
    primaryContainer = Color(0xFFCFE2FF), onPrimaryContainer = Color(0xFF052C65),
    secondary = Color(0xFF6C757D), onSecondary = Color.White,
    secondaryContainer = Color(0xFFE2E3E5), onSecondaryContainer = Color(0xFF2B2F32),
    tertiary = Color(0xFF0A58CA), onTertiary = Color.White,
    tertiaryContainer = Color(0xFF8BB7F9), onTertiaryContainer = Color(0xFF212529),
    error = Color(0xFFDC3545), onError = Color.White,
    errorContainer = Color(0xFFF8D7DA), onErrorContainer = Color(0xFF58151C),
    background = Color.White, onBackground = Color(0xFF212529),
    surface = Color.White, onSurface = Color(0xFF212529),
    surfaceVariant = Color(0xFFE9ECEF), onSurfaceVariant = Color(0xFF595C5F),
    outline = Color(0xFF6C757D), outlineVariant = Color(0xFFDEE2E6),
    surfaceContainerLowest = Color.White, surfaceContainerLow = Color(0xFFF8F9FA),
    surfaceContainer = Color(0xFFE9ECEF), surfaceContainerHigh = Color(0xFFE9ECEF),
    surfaceContainerHighest = Color(0xFFDEE2E6),
)

internal val DarkColors = darkColorScheme(
    primary = Color(0xFF6EA8FE), onPrimary = Color(0xFF031633),
    primaryContainer = Color(0xFF031633), onPrimaryContainer = Color(0xFF6EA8FE),
    secondary = Color(0xFFADB5BD), onSecondary = Color(0xFF212529),
    secondaryContainer = Color(0xFF161719), onSecondaryContainer = Color(0xFFA7ACB1),
    tertiary = Color(0xFF8BB7F9), onTertiary = Color(0xFF212529),
    tertiaryContainer = Color(0xFF8BB7F9), onTertiaryContainer = Color(0xFF212529),
    error = Color(0xFFEA868F), onError = Color(0xFF2C0B0E),
    errorContainer = Color(0xFF2C0B0E), onErrorContainer = Color(0xFFEA868F),
    background = Color(0xFF212529), onBackground = Color(0xFFDEE2E6),
    surface = Color(0xFF212529), onSurface = Color(0xFFDEE2E6),
    surfaceVariant = Color(0xFF343A40), onSurfaceVariant = Color(0xFFA8ACB0),
    outline = Color(0xFFADB5BD), outlineVariant = Color(0xFF495057),
    surfaceContainerLowest = Color(0xFF1A1D20), surfaceContainerLow = Color(0xFF2B3035),
    surfaceContainer = Color(0xFF343A40), surfaceContainerHigh = Color(0xFF343A40),
    surfaceContainerHighest = Color(0xFF495057),
)

/** Website colors that have no slot in the Material scheme (design-tokens.md, section 1.2). */
@Immutable
data class FrostColors(
    val topBar: Color, val onTopBar: Color,
    val warningContainer: Color, val onWarningContainer: Color, val warningBorder: Color,
    val successContainer: Color, val onSuccessContainer: Color,
    val infoBorder: Color, val dangerBorder: Color,
)

internal val LightFrostColors = FrostColors(
    topBar = Color(0xFF212529), onTopBar = Color.White,
    warningContainer = Color(0xFFFFF3CD), onWarningContainer = Color(0xFF664D03), warningBorder = Color(0xFFFFE69C),
    successContainer = Color(0xFFD1E7DD), onSuccessContainer = Color(0xFF0A3622),
    infoBorder = Color(0xFF9EC5FE), dangerBorder = Color(0xFFF1AEB5),
)

internal val DarkFrostColors = FrostColors(
    topBar = Color(0xFF2B3035), onTopBar = Color.White,
    warningContainer = Color(0xFF332701), onWarningContainer = Color(0xFFFFDA6A), warningBorder = Color(0xFF997404),
    successContainer = Color(0xFF051B11), onSuccessContainer = Color(0xFF75B798),
    infoBorder = Color(0xFF084298), dangerBorder = Color(0xFF842029),
)

val LocalFrostColors = staticCompositionLocalOf { LightFrostColors }
