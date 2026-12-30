# mobile-app/android — Frost alert Android app

Native Android app (Kotlin, Jetpack Compose, Material 3). Specification: [`../SPEC.md`](../SPEC.md).

- Application id: `net.frostalerts.app` (release), `net.frostalerts.app.debug` (debug, installs next to the release build, named `DEV …` in the app drawer)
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
./gradlew installDebug        # build and install on every connected phone and running emulator (see Local backend)
./gradlew testDebugUnitTest   # unit tests
./gradlew lintDebug           # Android lint, report in app/build/reports/
./gradlew bundleRelease       # release AAB in app/build/outputs/bundle/release/ (signed when the upload key is set, see Pipeline)
```

On Windows, use `.\gradlew` from PowerShell.

`installDebug` does not restart the app: close and reopen it to see the change.

## Backend URL

The app calls `mobile-api` at the URL set by the Gradle property `frostalert.apiBaseUrl` in
[`gradle.properties`](gradle.properties). It goes into `BuildConfig.API_BASE_URL`, used by the HTTP client
(`data/api/ApiClient.kt`). It is never hard-coded in the code, so a custom domain can replace it later.

- It must end with `/`: the build fails otherwise.
- It includes the `/api/` route prefix of Azure Functions (`mobile-api` keeps the default prefix), but not the API
  version (`v1/`): the version is in `data/api/MobileApi.kt`, with the models that depend on it.
- Debug and release builds use the same URL by default. Production checks [Play Integrity](#play-integrity), so
  **a debug build cannot sign in or sign up there** (`403`): use the [local backend](#local-backend).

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

**Phone or emulator.** Use a physical phone when `adb devices` lists one: it is faster than the emulator and
needs no change to the app. Keep the emulator for the review screenshots
([`../ux-review/`](../ux-review/README.md)): they are taken on a 720 × 1280, 320 dpi emulator, and a personal
phone's status bar can show private notifications.

#### Physical phone (preferred)

`adb reverse` makes the phone's `localhost:7074` reach port 7074 on the host machine, over USB. Repeat it for any
other host port the app must reach, and again after reconnecting the phone:

```bash
adb reverse tcp:7074 tcp:7074
./gradlew installDebug -Pfrostalert.apiBaseUrl=http://localhost:7074/api/
```

```powershell
adb reverse tcp:7074 tcp:7074
.\gradlew installDebug "-Pfrostalert.apiBaseUrl=http://localhost:7074/api/"
```

`adb reverse --remove-all` undoes it. `adb shell pm clear net.frostalerts.app.debug` resets the app (session,
"permission already asked" flag) without reinstalling it.

#### Emulator (final screenshots)

The emulator reaches the host machine at `10.0.2.2`:

```bash
./gradlew installDebug -Pfrostalert.apiBaseUrl=http://10.0.2.2:7074/api/
```

```powershell
.\gradlew installDebug "-Pfrostalert.apiBaseUrl=http://10.0.2.2:7074/api/"
```

#### Phone and emulator both connected

`installDebug` installs on **every** connected device. To target one, set `ANDROID_SERIAL` to its serial from
`adb devices` (for example `emulator-5554`), for Gradle and `adb` alike:

```bash
ANDROID_SERIAL=emulator-5554 ./gradlew installDebug -Pfrostalert.apiBaseUrl=http://10.0.2.2:7074/api/
```

```powershell
$env:ANDROID_SERIAL = "emulator-5554"
.\gradlew installDebug "-Pfrostalert.apiBaseUrl=http://10.0.2.2:7074/api/"
```

An app built for `10.0.2.2` cannot reach the backend from a phone, and one built for `localhost` cannot from the
emulator (unless `adb reverse` is also run on the emulator).

Android blocks plain `http` by default. Debug builds allow it for `10.0.2.2` and `localhost` only
([`app/src/debug/res/xml/network_security_config.xml`](app/src/debug/res/xml/network_security_config.xml),
merged by `app/src/debug/AndroidManifest.xml`). Release builds have no such exception: https only.

Run `./gradlew installDebug` without the property again to go back to the default backend.

## Code layout

| Path | What |
|---|---|
| `app/src/main/java/net/frostalerts/app/data/api/` | Retrofit interface of `mobile-api`, error mapping (`400`, `401`, `403`, `409`, `410`, `429` + `Retry-After`) |
| `app/src/main/java/net/frostalerts/app/data/integrity/` | Play Integrity tokens for the checked calls, release builds only (see [Play Integrity](#play-integrity)) |
| `app/src/main/java/net/frostalerts/app/data/session/` | device session: email, device token encrypted with an Android Keystore key, `installId` |
| `app/src/main/java/net/frostalerts/app/data/` | sign-in calls (`AuthRepository`), locations and forecasts (`LocationsRepository`), alert rule and temperature format (`Temperature.kt`), early start of the backend (`BackendWarmUp`), email and code validation, language sent to the backend |
| `app/src/main/java/net/frostalerts/app/push/` | Firebase registration, refresh (WorkManager), notification channels and display |
| `app/src/main/java/net/frostalerts/app/ui/notifications/` | notification permission screen |
| `app/src/main/java/net/frostalerts/app/ui/onboarding/` | Welcome, Email and Code screens |
| `app/src/main/java/net/frostalerts/app/ui/home/` | signed-in part: locations, pending or no location screen, and location detail. One `HomeViewModel` for all, reloaded when its data is older than 30 minutes |
| `app/src/main/java/net/frostalerts/app/ui/settings/` | Settings screen: language, logout |
| `app/src/main/java/net/frostalerts/app/ui/theme/` | all colors and type (spec 6.7): screens use no hard-coded colors |
| `app/src/main/res/values/`, `values-fr/` | English (default) and French texts (spec 6.5) |
| `app/src/main/res/drawable/`, `mipmap*/` | app icon (thermometer and snowflake, from the website hero illustration) and notification icon (snowflake, from the website favicon) |
| `store/` | Play Store listing: texts, screenshots and feature graphic ([`store/README.md`](store/README.md)), and the icon `play-icon.png` (512 × 512), exported from `play-icon.svg`. Everything is uploaded by hand in the Play Console. Keep the icon in sync with `ic_launcher_foreground.xml` |

## Session

- The device token from `POST /auth/verify` is encrypted with an AES-GCM key kept in the Android Keystore, and
  stored in DataStore. It is never logged.
- A `401` from `mobile-api` clears the session and shows the welcome screen.
- Logout calls `DELETE /me/device`, then clears the session even when offline.
- The `installId` is created on first launch and kept until uninstall.
- App data is excluded from backups: a restored token could not be decrypted on another phone anyway.

## Push notifications

`batch` sends frost alerts with Firebase Cloud Messaging (spec 3.4, 6.3).

- **`app/google-services.json`** identifies the Firebase project. It is git-ignored, not committed (spec 7.1):
  each developer puts it in `app/` locally, and the `Release` job gets it from an Azure DevOps secure file
  ([Pipeline](#pipeline)). Download it from the Firebase console (*Project settings > Your apps*), once both
  `net.frostalerts.app` and `net.frostalerts.app.debug` are registered: one file covers both. **Without it the app
  builds with a warning and works, but never receives a push.**
- The phone is registered after sign-in, at each launch, when the language changes and once a month
  (`push/PushRegistration.kt`). Firebase identifies it by its installation ID, sent to `PUT /me/device` as `fcmToken`.
- Android 13 and later: the permission is asked once, after an explanation. When notifications are disabled, the
  locations screen shows a banner that opens the system settings.
- Logout removes the phone from `mobile-api` and from Firebase.

To receive a push on a test phone or an emulator with Google Play, see *Push notifications* in
[`../../apphost/README.md`](../../apphost/README.md#push-notifications). To check only what opening a notification does:

```bash
adb shell am start -n net.frostalerts.app.debug/net.frostalerts.app.MainActivity --es locationId <location RowKey>
```

## Play Integrity

`mobile-api` accepts `POST /auth/code`, `POST /auth/verify` and `POST /me/signup` only from the genuine app (spec
4.5). These calls are marked `@IntegrityChecked` in `data/api/MobileApi.kt`; `data/integrity/IntegrityInterceptor.kt`
adds a Play Integrity token in `X-Play-Integrity-Token`, bound to the route and the exact body bytes sent.

- **Release builds only.** Play does not know the debug package (`.debug`), so debug builds send no token. They work
  against a `mobile-api` that does not check tokens: the local one, by default.
- **`frostalert.cloudProjectNumber`**: number of the Google Cloud project linked to the app in the Play Console
  (*Test and release > App integrity*). It is not a secret. Optional for debug builds, required for release builds:
  the build fails without it. The pipeline passes it from the variable group ([Pipeline](#pipeline)).
- The token provider is prepared at launch (`PlayIntegrityTokens.prepare`), since that takes a few seconds. When no
  token can be had on the phone (Google Play missing or out of date), the call goes on without one; if `mobile-api`
  checks tokens, it answers `403` and the app asks the user to update the app and Google Play services. When a token
  may be had later (no network, Google busy, timeout), the call fails as a network error instead.
- To test it: install a release build from a Play testing track. A release build installed another way (`adb
  install`, an AAB converted locally) is not recognized by Play and gets `403`. Against the local backend, see
  *Play Integrity* in [`../../apphost/README.md`](../../apphost/README.md#play-integrity).

## Language

The app follows the phone language (English for any language other than French). The Settings screen lets the
user choose another language for the app only (`AppCompatDelegate.setApplicationLocales`). To test it from the
command line on Android 13 or later:

```bash
adb shell cmd locale set-app-locales net.frostalerts.app.debug --locales fr-FR
adb shell cmd locale set-app-locales net.frostalerts.app.debug --locales ""   # back to the phone language
adb shell cmd uimode night yes                                                # dark theme (no to go back)
```

## Pipeline

[`azure-pipelines.yml`](azure-pipelines.yml) runs on changes to `mobile-app/android`:

| Job | When | What |
|---|---|---|
| `CI` | every run (pull requests and `main`) | unit tests (results in the run's Tests tab) and lint |
| `Release` | `main` only, after `CI` | signed release AAB, published as the `android-release` artifact, and the R8 mapping as `android-release-mapping` |

The `Release` job needs the one-time setup below. Without it, the job fails; `CI` still runs.

### Signing: upload key and Play App Signing

Google Play uses **Play App Signing**: Google keeps the key that signs the app on users' phones, and the pipeline
signs the AAB with an **upload key**, which only proves to Play that the upload comes from us. If the upload key
is lost or leaked, Google can reset it (Play Console, *Test and release > App integrity*); the app key never
changes.

The release build reads the upload key from environment variables, never from the repository
([`app/build.gradle.kts`](app/build.gradle.kts)):

| Variable | Value |
|---|---|
| `ANDROID_KEYSTORE_PATH` | path of the keystore file (`.jks`). Not set: the release build is **unsigned** and Play refuses it |
| `ANDROID_KEYSTORE_PASSWORD` | keystore password |
| `ANDROID_KEY_ALIAS` | alias of the key in the keystore |
| `ANDROID_KEY_PASSWORD` | key password |

`*.jks` and `*.keystore` are git-ignored: never commit the keystore.

### One-time setup

1. **Create the upload keystore** (JDK `keytool`), outside the repository:

   ```bash
   keytool -genkeypair -v -keystore frostalert-upload.jks -alias upload -keyalg RSA -keysize 2048 -validity 10000
   ```

   Keep the keystore and its passwords in the team password manager: they are needed again for every new
   pipeline or machine.

2. **Upload the keystore to Azure DevOps**: *Pipelines > Library > Secure files > + Secure file*, file
   `frostalert-upload.jks` (the name is fixed in `azure-pipelines.yml`). In its *Pipeline permissions*, allow
   this pipeline (or approve the access request on its first run).

   Upload `google-services.json` the same way, as a secure file named `google-services.json` (also fixed in
   `azure-pipelines.yml`), and allow this pipeline. The `Release` job copies it into `app/`. To replace it, delete
   the secure file and upload the new one under the same name, then allow the pipeline again.

3. **Create the variable group** `android-signing` (*Pipelines > Library > + Variable group*), with the
   variables below. Lock the passwords (secret): secret variables reach the build only through the `env` mapping
   of the build step. In its *Pipeline permissions*, allow this pipeline.

   | Variable | Secret | Value |
   |---|---|---|
   | `androidKeystorePassword` | yes | keystore password |
   | `androidKeyAlias` | no | `upload` (the `-alias` of step 1) |
   | `androidKeyPassword` | yes | key password (the keystore password, unless another one was given to `keytool`) |
   | `cloudProjectNumber` | no | Google Cloud project number for Play Integrity (see [Play Integrity](#play-integrity)) |

4. **Create the app in the Play Console** (application id `net.frostalerts.app`) and complete the *App content*
   forms Play asks for before the first release (privacy policy, data safety, target audience, content rating):
   the answers are in [`store/README.md`](store/README.md#play-console-forms).

5. **Upload the first AAB by hand**: run the pipeline on `main`, download the `android-release` artifact, then in
   the Play Console *Test and release > Testing > Internal testing > Create new release*, upload the `.aab`.
   Play enrolls the app in Play App Signing and registers the key of this AAB as the upload key. Add the
   testers (an email list) in the *Testers* tab and share the opt-in link with them.

For the closed test with volunteers from the websites (invitation email to copy, steps before and after the test), see
[`store/closed-test.md`](store/closed-test.md).

### Each release

- **versionCode**: Play refuses a `versionCode` it has already received. The pipeline passes `Build.BuildId`
  (`-Pfrostalert.versionCode=...`), which grows with every run. Without the property (local builds) it is `1`.
  Release the newest AAB: an older run has a smaller `versionCode`.
- **versionName** (`0.8.0`, shown to users): change it by hand in `app/build.gradle.kts`.
- **Backend**: the release build uses `frostalert.apiBaseUrl` from `gradle.properties` (see
  [Backend URL](#backend-url)): it must be the production `mobile-api`.
- **R8 mapping**: the release build is minified. Upload `mapping.txt` from the `android-release-mapping`
  artifact on the release in the Play Console (*App bundle explorer > Downloads > ReTrace mapping file*), so crash
  stack traces are readable.
- **Native debug symbols**: release AABs include available full symbols for Play to use automatically. Symbols
  already stripped from third-party libraries cannot be recovered; build with `--info` to check for stripped
  native debug metadata. This does not add symbols to releases already uploaded.
- Uploads are manual for now. Uploading from the pipeline to the internal testing track would need a Google
  Cloud service account with access to the Play Console, and works only after the first manual upload.

### Signed build on a developer machine

Set the four variables, then build:

```powershell
$env:ANDROID_KEYSTORE_PATH = "C:\keys\frostalert-upload.jks"
$env:ANDROID_KEY_ALIAS = "upload"
$env:ANDROID_KEYSTORE_PASSWORD = Read-Host "Keystore password"
$env:ANDROID_KEY_PASSWORD = Read-Host "Key password"
.\gradlew bundleRelease "-Pfrostalert.cloudProjectNumber=<project number>"
```
