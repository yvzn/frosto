# Design tokens: website (Bootstrap 5.3) → app (Material 3)

Goal: the app should look like the website. The website is stock Bootstrap **5.3.8** with very few overrides, so the app can copy Bootstrap's values into the Material 3 theme. Everything below is theme configuration plus a few small wrappers. No custom widgets.

Today the app's palette is generated from the brand blue (`ui/theme/Color.kt`). That generator tints every neutral blue-lavender (`#F9F9FF` background, `#E2E2E9` cards) and moves the primary to `#0B5ED7`. The website uses pure greys and `#0D6EFD`. This document replaces the generated palette.

Units: 1 rem = 16 px on the website = 16 dp (or 16 sp for text) in the app.

## 1. Color roles

Light values are Bootstrap's `:root` values. Dark values are Bootstrap's own `[data-bs-theme=dark]` values: the website has no dark mode, so we borrow Bootstrap's to stay in the same family. Contrast ratios were checked against WCAG AA.

### 1.1 Material color scheme

| M3 role | Light | Dark | Bootstrap source | Used for |
|---|---|---|---|---|
| `primary` | `#0D6EFD` | `#6EA8FE` | `--bs-primary` / dark `--bs-link-color` | Filled buttons, links, checkbox, focused field |
| `onPrimary` | `#FFFFFF` | `#031633` | | Text on filled buttons (4.5:1 / 7.5:1) |
| `primaryContainer` | `#CFE2FF` | `#031633` | `--bs-primary-bg-subtle` | Info alert background, selected chip |
| `onPrimaryContainer` | `#052C65` | `#6EA8FE` | `--bs-primary-text-emphasis` | Text on the above |
| `secondary` | `#6C757D` | `#ADB5BD` | `--bs-secondary` | Outlined (secondary) button text and border |
| `onSecondary` | `#FFFFFF` | `#212529` | | |
| `secondaryContainer` | `#E2E3E5` | `#161719` | `--bs-secondary-bg-subtle` | (unused for now) |
| `onSecondaryContainer` | `#2B2F32` | `#A7ACB1` | `--bs-secondary-text-emphasis` | |
| `tertiary` | `#0A58CA` | `#8BB7F9` | Website illustrations (ice blue) | Snowflake icon outside frost rows |
| `onTertiary` | `#FFFFFF` | `#212529` | | |
| `tertiaryContainer` | `#8BB7F9` | `#8BB7F9` | Website illustrations | **Frost day row** (same in both themes) |
| `onTertiaryContainer` | `#212529` | `#212529` | | Text and snowflake on frost rows (7.5:1) |
| `error` | `#DC3545` | `#EA868F` | `--bs-danger` / dark `--bs-danger-text-emphasis` | Field errors, field border in error |
| `onError` | `#FFFFFF` | `#2C0B0E` | | Solid "Delete my account" button |
| `errorContainer` | `#F8D7DA` | `#2C0B0E` | `--bs-danger-bg-subtle` | Server error alert |
| `onErrorContainer` | `#58151C` | `#EA868F` | `--bs-danger-text-emphasis` | |
| `background`, `surface` | `#FFFFFF` | `#212529` | `--bs-body-bg` | Screen background |
| `onBackground`, `onSurface` | `#212529` | `#DEE2E6` | `--bs-body-color` | Body text |
| `onSurfaceVariant` | `#595C5F` | `#A8ACB0` | `--bs-secondary-color` (75 % body color, flattened) | Muted text: lead paragraphs, labels, threshold, "Max" (6.4:1 or more on every surface) |
| `surfaceContainerLowest` | `#FFFFFF` | `#1A1D20` | | |
| `surfaceContainerLow` | `#F8F9FA` | `#2B3035` | `--bs-tertiary-bg` (`.bg-light`) | Grey bands, like the website's sections and footer |
| `surfaceContainer` | `#E9ECEF` | `#343A40` | `--bs-secondary-bg` | Skeleton placeholders |
| `surfaceContainerHigh` | `#E9ECEF` | `#343A40` | | |
| `surfaceContainerHighest` | `#DEE2E6` | `#495057` | | |
| `surfaceVariant` | `#E9ECEF` | `#343A40` | | |
| `outline` | `#6C757D` | `#ADB5BD` | `--bs-secondary` | Text field and outlined button borders. Must reach 3:1 (WCAG 1.4.11), so not `#DEE2E6` |
| `outlineVariant` | `#DEE2E6` | `#495057` | `--bs-border-color` | Card borders, dividers |

Do not use `#6C757D` for muted text on the grey band `#F8F9FA`: it drops to 4.45:1 and fails AA. Use `onSurfaceVariant` (`#595C5F`), which is what Bootstrap 5.3 itself computes.

### 1.2 Extra brand colors (not in the M3 scheme)

M3 has no slots for these. Put them in a small `FrostColors` class provided through a `CompositionLocal` (snippet in section 6).

| Token | Light | Dark | Bootstrap source | Used for |
|---|---|---|---|---|
| `topBar` | `#212529` | `#2B3035` | `.text-bg-dark` (website header) | Top app bar and status bar, on every screen |
| `onTopBar` | `#FFFFFF` | `#FFFFFF` | | Title, back arrow, gear (15:1 / 13:1) |
| `warningContainer` | `#FFF3CD` | `#332701` | `--bs-warning-bg-subtle` | "Notifications are off" banner |
| `onWarningContainer` | `#664D03` | `#FFDA6A` | `--bs-warning-text-emphasis` | (7.2:1 / 10.8:1) |
| `warningBorder` | `#FFE69C` | `#997404` | `--bs-warning-border-subtle` | |
| `successContainer` | `#D1E7DD` | `#051B11` | `--bs-success-bg-subtle` | "No frost expected" chip, approved request |
| `onSuccessContainer` | `#0A3622` | `#75B798` | `--bs-success-text-emphasis` | |
| `infoBorder` | `#9EC5FE` | `#084298` | `--bs-primary-border-subtle` | Border of info alerts (signed-out messages) |
| `dangerBorder` | `#F1AEB5` | `#842029` | `--bs-danger-border-subtle` | Border of server error alerts |
| `primaryPressed` | `#0A58CA` | `#0A58CA` | `.btn-primary:active` | Pressed filled button |

Window background (`res/values/colors.xml`, `values-night/colors.xml`): `#FFFFFF` / `#212529`, so there is no lavender flash before Compose draws.

## 2. Typography

System font (Roboto), as today. The website's look comes from **light (300) large headings** and **light, grey lead text**. Line heights follow Bootstrap: 1.2 for headings, 1.5 for body text.

| M3 style | Size / line height | Weight | Website equivalent | Used for |
|---|---|---|---|---|
| `displaySmall` | 32 / 38 sp | Light 300 | `h1.fw-light` (2em, set in `main.css`) | Welcome title "Anticipate frost" |
| `headlineMedium` | 28 / 34 sp | Light 300 | `h1.fw-light` on inner pages | Screen titles: "Your email address", "Enter the code", "Request received" |
| `headlineSmall` | 24 / 29 sp | Medium 500 | `h2` | Section titles (pending requests, settings groups) |
| `titleLarge` | 20 / 24 sp | Regular 400 | `.navbar-brand` (1.25rem) | Top bar title ("Frost Alerts", "Lyon, France") |
| `titleMedium` | 20 / 24 sp | Medium 500 | `h5` (FAQ questions) | Card title (city) |
| `titleSmall` | 16 / 24 sp | Medium 500 | `<strong>` body | Card status line ("Frost Tue & Wed") |
| `bodyLarge` | 16 / 24 sp | Regular 400 | body text | Paragraphs, list rows, field input |
| `bodyMedium` | 14 / 21 sp | Regular 400 | `small` (.875em) | Secondary lines, credit, app version |
| `bodySmall` | 14 / 21 sp | Regular 400 | `.invalid-feedback` (.875em) | Field errors and helper text |
| `labelLarge` | 16 / 24 sp | Regular 400 | `.btn` (1rem, weight 400) | Button text |
| `labelMedium` | 14 / 20 sp | Medium 500 | `.badge` (simplified) | Chips, "Today" column header |
| `labelSmall` | 12 / 16 sp | Medium 500 | | Rare: tiny captions |
| *lead* (extra) | 20 / 30 sp | Light 300 | `.lead` (1.25rem, 300) + `.text-muted` | Intro paragraph under a screen title, always in `onSurfaceVariant` |

`lead` has no M3 slot: add it as an extension property (`val Typography.lead: TextStyle`), see section 6.

Check the French screens after the switch: `displaySmall` at 32 sp light is the line most likely to wrap.

## 3. Shapes

Bootstrap radii: `0.25rem` (sm), `0.375rem` (default), `0.5rem` (lg). Material's defaults are much rounder (pill buttons, 12 dp cards).

| M3 shape | Value | Bootstrap | Components that read it |
|---|---|---|---|
| `extraSmall` | 6 dp | `--bs-border-radius` | `OutlinedTextField`, `Snackbar` |
| `small` | 6 dp | `--bs-border-radius` | **Buttons (see note)**. Frost days use a smaller 3 dp, so they do not look like buttons |
| `medium` | 8 dp | `--bs-border-radius-lg` | `Card`, `OutlinedCard`, alerts |
| `large` | 8 dp | `--bs-border-radius-lg` | Bottom sheets, navigation drawer |
| `extraLarge` | 8 dp | `.modal` (`--bs-border-radius-lg`) | `AlertDialog` |

Note: M3 `Button`, `OutlinedButton` and `TextButton` use a full (pill) radius that the `Shapes` scale does **not** control. Pass `shape = MaterialTheme.shapes.small` explicitly, or better, use the two small wrappers in section 6 so no screen forgets it.

## 4. Spacing and sizes

Bootstrap spacers (`$spacer` = 1rem):

| Token | dp | Bootstrap | Used for |
|---|---|---|---|
| `space1` | 4 | `-1` | Icon to text inside a chip |
| `space2` | 8 | `-2` | Between frost rows, between buttons in a row |
| `space3` | 16 | `-3` | Card padding (`.card-body`), field to field (`.mb-3`) |
| `space4` | 24 | `-4` | Screen side padding (`.p-4`), between cards |
| `space5` | 48 | `-5` | Vertical padding of a grey band (`.py-5`), above a hero illustration |

| Element | Value | Website |
|---|---|---|
| Full-width primary button | height 48 dp, side padding 16 dp, `labelLarge` at 20 sp | `.btn-lg` |
| Inline button | height 48 dp (Android touch target), side padding 12 dp | `.btn` (38 px, raised to 48 for touch) |
| Disabled button | 65 % opacity of the normal colors, not grey | `.btn:disabled` |
| Card | 1 dp border `outlineVariant`, background `surface`, **elevation 0** | `.card` / `.border.rounded-3` |
| Top bar | `topBar` color, no shadow, 64 dp | `header.text-bg-dark` |
| Divider | 1 dp `outlineVariant` | `hr` / `.border-top` |
| Text field | `OutlinedTextField` with `extraSmall` (6 dp), border `outline` | `.form-control` |
| Hero illustration | max width 60 % of screen, centered | `.hero-img-compact` |

## 5. Components

| App element | Today | Target | M3 component and settings |
|---|---|---|---|
| Top bar | White, black title | Dark band with the brand name, like the website header | `TopAppBar` with `topAppBarColors(containerColor = topBar, titleContentColor = onTopBar, navigationIconContentColor = onTopBar, actionIconContentColor = onTopBar)`. Status bar draws the same color: `enableEdgeToEdge(statusBarStyle = SystemBarStyle.dark(TRANSPARENT))` so the status icons are white in both themes |
| Main action ("Get started", "Send the code", "Confirm") | Pill, `#0B5ED7` | `.btn-primary .btn-lg` | `AppPrimaryButton` (section 6) |
| Secondary action ("Log out", "Cancel", "Open settings" in the warning banner) | Pill outline | `.btn-outline-primary`: blue text and border, since a grey outline reads as disabled on Android. Disabled at 65 % | `AppSecondaryButton` (section 6), `color = primary` by default |
| Link action ("Change email address", "terms of use" inside the consent label) | `TextButton`, bold | Plain link, `primary`, underlined | `TextButton` with `shapes.small` and `TextDecoration.Underline`, or a `LinkAnnotation` inside the text |
| Destructive ("Delete my account") | Red text | `.btn-outline-danger` in Settings, `.btn-danger` on the confirmation screen | `OutlinedButton` with `error` color / `Button` with `containerColor = error` |
| Location card | Filled grey (`surfaceContainerHighest`) | White, thin border, chevron, ripple on tap | `OutlinedCard(onClick, border = BorderStroke(1.dp, outlineVariant), colors = cardColors(containerColor = surface))` |
| Frost day | `#8BB7F9` + snowflake | Unchanged color (it already matches the illustrations), radius 3 dp. Other days have no fill: plain columns between thin lines | `tertiaryContainer` / `onTertiaryContainer`, `RoundedCornerShape(3.dp)`; `VerticalDivider` between the day columns |
| Server error | Red text above the button | `.alert-danger` | Row with icon, `errorContainer` background, `dangerBorder` 1 dp, `shapes.medium`, padding 16 dp |
| Signed-out message | Lavender block | `.alert-primary` | Same alert, `primaryContainer` + `infoBorder` + info icon |
| Notifications off | `errorContainer` (very loud in dark) | `.alert-warning` | Same alert, `warningContainer` + `warningBorder` + warning icon, outlined button inside in `onWarningContainer`, 48 dp touch target |
| Pending request | Outlined card | Plain row on `.bg-light`, no border: it cannot be tapped | `Column` on `surfaceContainerLow`, `shapes.medium`, grey "Waiting for validation" text |
| Frost status ("Frost Tue & Wed") | Pill | Plain line with an icon, no pill: it cannot be tapped | `Row(Icon, Text(titleSmall))` in `primary` (frost) or `onSuccessContainer` (none), readable on the card in both themes. The threshold on the detail is grey `bodyMedium` text |
| Screen sections (Welcome) | Flat white | Alternate white / `.bg-light` bands like the website | `Box(Modifier.background(surfaceContainerLow))` with 48 dp vertical padding |
| Main action of a single-action screen | Inside the scrolling column | Pinned at the bottom, with its error alert right above it | `FramedScreen(actions = { … })`: the content scrolls above, a `HorizontalDivider` shows while some of it is hidden |
| Settings | Flat sections and lines | Usual Android settings | `ListItem` rows under small `primary` section headers; Log out / Delete my account as a pair of outlined buttons (primary / danger) |
| Loading on submit | Button turns grey | Spinner inside the button + "Sending…" | `CircularProgressIndicator(Modifier.size(20.dp), strokeWidth = 2.dp, color = onPrimary)` inside `AppPrimaryButton` |

**Rule:** borders and fills mean "tappable". Information gets typography and color only.

## 6. Code sketch

For `ui/theme/`. The values are final, the structure is a suggestion.

```kotlin
// Color.kt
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
```

```kotlin
// Type.kt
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
```

```kotlin
// Shape.kt
internal val AppShapes = Shapes(
    extraSmall = RoundedCornerShape(6.dp),
    small = RoundedCornerShape(6.dp),
    medium = RoundedCornerShape(8.dp),
    large = RoundedCornerShape(8.dp),
    extraLarge = RoundedCornerShape(8.dp),
)
```

```kotlin
// Theme.kt
@Composable
fun FrostAlertTheme(darkTheme: Boolean = isSystemInDarkTheme(), content: @Composable () -> Unit) {
    CompositionLocalProvider(LocalFrostColors provides if (darkTheme) DarkFrostColors else LightFrostColors) {
        MaterialTheme(
            colorScheme = if (darkTheme) DarkColors else LightColors,
            typography = AppTypography,
            shapes = AppShapes,
            content = content,
        )
    }
}
```

```kotlin
// ui/common/AppButtons.kt
/** Bootstrap .btn-primary .btn-lg: full width, 6 dp corners, spinner while busy. */
@Composable
fun AppPrimaryButton(text: String, busyText: String, busy: Boolean, onClick: () -> Unit, modifier: Modifier = Modifier) {
    Button(
        onClick = onClick,
        enabled = !busy,
        shape = MaterialTheme.shapes.small,
        contentPadding = PaddingValues(horizontal = 16.dp),
        colors = ButtonDefaults.buttonColors(
            // Bootstrap fades a busy or disabled button to 65 % instead of greying it out.
            disabledContainerColor = MaterialTheme.colorScheme.primary.copy(alpha = 0.65f),
            disabledContentColor = MaterialTheme.colorScheme.onPrimary,
        ),
        modifier = modifier.fillMaxWidth().heightIn(min = 48.dp),
    ) {
        if (busy) {
            CircularProgressIndicator(Modifier.size(20.dp), strokeWidth = 2.dp, color = MaterialTheme.colorScheme.onPrimary)
            Spacer(Modifier.width(8.dp))
        }
        Text(if (busy) busyText else text, style = MaterialTheme.typography.labelLarge.copy(fontSize = 20.sp))
    }
}

/** Bootstrap .btn-outline-primary: a grey outline reads as disabled on Android. */
@Composable
fun AppSecondaryButton(text: String, onClick: () -> Unit, modifier: Modifier = Modifier) {
    OutlinedButton(
        onClick = onClick,
        shape = MaterialTheme.shapes.small,
        border = BorderStroke(1.dp, MaterialTheme.colorScheme.primary),
        colors = ButtonDefaults.outlinedButtonColors(contentColor = MaterialTheme.colorScheme.primary),
        contentPadding = PaddingValues(horizontal = 12.dp),
        modifier = modifier.heightIn(min = 48.dp),
    ) { Text(text) }
}
```

## 7. Places that need changes after the theme switch

Found by a quick search of `ui/`. They hard-code roles that change meaning:

- `HomeScreen.kt:104`: notification banner uses `errorContainer` → switch to `warningContainer` with `warningBorder`.
- 9 uses of `colorScheme.error` for server errors as plain red text → the alert component in section 5.
- 3 `Card(` → `OutlinedCard` with the border above (a filled `Card` would now read `surfaceContainerHighest`, `#DEE2E6`).
- 9 `Button(` and 4 `OutlinedButton(` → `AppPrimaryButton` / `AppSecondaryButton`.
- 5 `TopAppBar(` → dark colors; the Welcome, Email and Code screens have no top bar today and should get one with the brand name.
- `res/values/colors.xml` and `values-night/colors.xml`: `window_background` → `#FFFFFF` / `#212529`.

## 8. What stays as is

- Ice blue `#8BB7F9` for frost days, with the snowflake icon (never color alone).
- System font, Material components, light and dark following the phone, dynamic color off.

The launcher icon did change, in 0.6.0: thermometer and snowflake in `#212529` on the ice blue `#8BB7F9`, instead of a white snowflake on `#0D6EFD`.
