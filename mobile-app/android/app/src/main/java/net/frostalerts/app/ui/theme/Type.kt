package net.frostalerts.app.ui.theme

import androidx.compose.material3.Typography
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.sp

// Bootstrap type scale with the system font: light large headings, 1.2 line height for headings,
// 1.5 for body text (design-tokens.md, section 2).

private fun style(size: Int, line: Int, weight: FontWeight) =
    TextStyle(fontSize = size.sp, lineHeight = line.sp, fontWeight = weight)

internal val AppTypography = Typography(
    displaySmall = style(32, 38, FontWeight.Light),
    headlineMedium = style(28, 34, FontWeight.Light),
    headlineSmall = style(24, 29, FontWeight.Medium),
    titleLarge = style(20, 24, FontWeight.Normal),
    titleMedium = style(20, 24, FontWeight.Medium),
    titleSmall = style(16, 24, FontWeight.Medium),
    bodyLarge = style(16, 24, FontWeight.Normal),
    bodyMedium = style(14, 21, FontWeight.Normal),
    bodySmall = style(14, 21, FontWeight.Normal),
    labelLarge = style(16, 24, FontWeight.Normal),
    labelMedium = style(14, 20, FontWeight.Medium),
    labelSmall = style(12, 16, FontWeight.Medium),
)

/** Bootstrap `.lead`: intro paragraph under a title. Use with onSurfaceVariant. */
val Typography.lead: TextStyle get() = style(20, 30, FontWeight.Light)
