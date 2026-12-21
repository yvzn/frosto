package net.frostalerts.app.ui.theme

import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Shapes
import androidx.compose.ui.unit.dp

// Bootstrap radii: 6 dp (--bs-border-radius) and 8 dp (--bs-border-radius-lg).
// Buttons ignore this scale: use AppPrimaryButton and AppSecondaryButton (ui/common/AppButtons.kt).
internal val AppShapes = Shapes(
    extraSmall = RoundedCornerShape(6.dp),
    small = RoundedCornerShape(6.dp),
    medium = RoundedCornerShape(8.dp),
    large = RoundedCornerShape(8.dp),
    extraLarge = RoundedCornerShape(8.dp),
)
