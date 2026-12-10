# mobile-app/android — Frost alert Android app

Native Android app (Kotlin, Jetpack Compose, Material 3). Specification: [`../SPEC.md`](../SPEC.md).

- Application id: `net.frostalerts.app` (release), `net.frostalerts.app.debug` (debug, installs next to the release build)
- `minSdk` 24, `targetSdk` 36, `compileSdk` 37
- Backend: `mobile-api` (see [Backend URL](#backend-url))

## Requirements

- JDK 17 or later (`JAVA_HOME`)
- Android SDK with platform 37 (`ANDROID_HOME`, or `sdk.dir` in `local.properties`, which Android Studio creates)

The Gradle wrapper downloads Gradle itself.

## Commands

Run from `mobile-app/android`:

```bash
./gradlew assembleDebug       # build app/build/outputs/apk/debug/app-debug.apk
./gradlew installDebug        # build and install on the running emulator or connected phone
./gradlew testDebugUnitTest   # unit tests
./gradlew lintDebug           # Android lint, report in app/build/reports/
```

On Windows, use `.\gradlew` from PowerShell.

`installDebug` does not restart the app: close and reopen it to see the change.

## Backend URL

The app calls `mobile-api` at the URL set by the Gradle property `frostalert.apiBaseUrl` in
[`gradle.properties`](gradle.properties). It goes into `BuildConfig.API_BASE_URL`, used by the HTTP client
(`data/api/ApiClient.kt`). It is never hard-coded in the code, so a custom domain can replace it later.

- It must end with `/`: the build fails otherwise.
- It includes the `/api/` route prefix of Azure Functions (`mobile-api` keeps the default prefix).
- Debug and release builds use the same URL by default: **a sign-in from a debug build sends a real code email**.

To use another backend for one build, override the property on the command line:

```bash
./gradlew installDebug -Pfrostalert.apiBaseUrl=https://example.azurewebsites.net/api/
```

**PowerShell**: quote the whole argument. Unquoted, PowerShell splits it at the first `.` and Gradle fails with
`Cannot locate tasks that match '.apiBaseUrl=...'`:

```powershell
.\gradlew installDebug "-Pfrostalert.apiBaseUrl=https://example.azurewebsites.net/api/"
```

### Local backend

The Aspire AppHost ([`../../apphost`](../../apphost/README.md)) runs `mobile-api` on port **7074**. It is
start-on-demand (it would send real code emails), except with `MOCKS=scaleway` (or `MOCKS=all`): it then starts
automatically and code emails land in the mock inbox (`http://localhost:7090/`).

The emulator reaches the host machine at `10.0.2.2`:

```bash
./gradlew installDebug -Pfrostalert.apiBaseUrl=http://10.0.2.2:7074/api/
```

```powershell
.\gradlew installDebug "-Pfrostalert.apiBaseUrl=http://10.0.2.2:7074/api/"
```

Android blocks plain `http` by default. Debug builds allow it for `10.0.2.2` and `localhost` only
([`app/src/debug/res/xml/network_security_config.xml`](app/src/debug/res/xml/network_security_config.xml),
merged by `app/src/debug/AndroidManifest.xml`). Release builds have no such exception: https only.

Run `./gradlew installDebug` without the property again to go back to the default backend.

## Code layout

| Path | What |
|---|---|
| `app/src/main/java/net/frostalerts/app/data/api/` | Retrofit interface of `mobile-api`, error mapping (`400`, `401`, `429` + `Retry-After`) |
| `app/src/main/java/net/frostalerts/app/data/session/` | device session: email, device token encrypted with an Android Keystore key, `installId` |
| `app/src/main/java/net/frostalerts/app/data/` | sign-in calls (`AuthRepository`), email and code validation, language sent to the backend |
| `app/src/main/java/net/frostalerts/app/ui/onboarding/` | Welcome, Email and Code screens |
| `app/src/main/java/net/frostalerts/app/ui/signedin/` | temporary signed-in screen (language, logout) until the locations screens |
| `app/src/main/java/net/frostalerts/app/ui/theme/` | all colors and type (spec 6.7): screens use no hard-coded colors |
| `app/src/main/res/values/`, `values-fr/` | English (default) and French texts (spec 6.5) |
| `app/src/main/res/drawable/`, `mipmap*/` | snowflake app icon and notification icon, from the website favicon |

## Session

- The device token from `POST /auth/verify` is encrypted with an AES-GCM key kept in the Android Keystore, and
  stored in DataStore. It is never logged.
- A `401` from `mobile-api` clears the session and shows the welcome screen.
- Logout calls `DELETE /me/device`, then clears the session even when offline.
- The `installId` is created on first launch and kept until uninstall.
- App data is excluded from backups: a restored token could not be decrypted on another phone anyway.

## Language

The app follows the phone language (English for any language other than French). The signed-in screen lets the
user choose another language for the app only (`AppCompatDelegate.setApplicationLocales`). To test it from the
command line on Android 13 or later:

```bash
adb shell cmd locale set-app-locales net.frostalerts.app.debug --locales fr-FR
adb shell cmd locale set-app-locales net.frostalerts.app.debug --locales ""   # back to the phone language
adb shell cmd uimode night yes                                                # dark theme (no to go back)
```

## Pipeline

[`azure-pipelines.yml`](azure-pipelines.yml) builds the debug APK, runs the unit tests and lint, and publishes
the APK as the `android-debug` artifact. It runs on changes to `mobile-app/android`.
