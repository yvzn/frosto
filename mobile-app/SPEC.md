# Frost alert Android app: specification

Status: draft, 2026-12-01

## 1. Goal

A native Android companion app that:

- lets new users sign up, and existing subscribers link their subscription, entirely inside the app, with no copy-pasting of identifiers;
- shows the weather forecast and the frost threshold for each of the user's locations;
- delivers frost alerts as **push notifications** (Firebase Cloud Messaging), computed by the existing batch.

The Vue prototype in `app/` is replaced by this app. The website and the email alerts keep working as today.

## 2. Decisions

| # | Topic | Decision |
|---|---|---|
| D1 | App technology | Native Kotlin + Jetpack Compose, in `mobile-app/android`. No PWA (users don't know how to install them, and service worker upgrades are unreliable), no Capacitor. |
| D2 | Notification model | Push (FCM), sent by `batch`. No polling from the phone. |
| D3 | Backend for the app | New Azure Function App `mobile-api`, with its own lifecycle, separate from `api` and `support`. |
| D4 | Identity | The user is identified by a **verified email address** (6-digit code sent by email). Devices are linked to the email, **not** to a location key. |
| D5 | Code emails | Sent directly from `mobile-api` through Scaleway. |
| D6 | Channels | Existing subscribers get email + push. New users who sign up in the app get push only, with an email fallback when they have no active device. |
| D7 | Forecast | New authenticated endpoint in `mobile-api`. The app does not use the anonymous `p`/`r` endpoint of `api`. |
| D8 | Account deletion | Available in the app (required by Google Play policy for apps that create accounts). |

### Why devices are linked to the email (D4)

When an admin validates a signup, they either create a new valid location (keeping the signup's `RowKey`), or, when the location already exists, add the email to the `users` field of the existing location. In the second case the signup's `RowKey` never becomes a valid location. The `PartitionKey` can also change when the country is edited.

The `users` field of `validlocation` is the only stable link between a person and their locations, so the app and the batch both go through the email.

## 3. User flows

### 3.1 Shared first step: verify the email

1. The user enters their email and accepts the terms.
2. The app calls `POST /auth/code`. `mobile-api` sends a 6-digit code by email.
3. The user enters the code (autofill or App Link from the email, when available).
4. The app calls `POST /auth/verify` and receives a device token. If the user deleted their account and the request is not processed yet (3.6), sign-in is refused with `409`: the app says that the deletion is being processed, that they can sign up again once it is done, and offers to go back to the email screen. This is checked only after the code is verified, so `POST /auth/code` still never says anything about the email.
5. The app asks for the notification permission (Android 13+), explaining why.
6. The app registers its Firebase installation ID with `PUT /me/device`.
7. The app calls `GET /me/locations`:
   - at least one active location: **existing user**, go to 3.2;
   - only pending signups: go to the "pending" screen (3.3, step 3);
   - nothing: **new user**, go to 3.3.

An **active location** is a valid location that is not disabled. A user whose locations are all disabled is a new user. `mobile-api` applies this rule: the app only looks at the two lists it receives.

### 3.2 Existing user

- Locations are shown immediately, with forecasts.
- The user is set to `channels = both`: they keep receiving emails and also get push.

### 3.3 New user

1. Signup form: city, zip code, country, temperature unit. The email is already known and cannot be edited.
2. The app calls `POST /me/signup`. The user is set to `channels = push`.
3. "Pending" screen: the request is waiting for validation, the user will get a notification when it is active.
4. The admin validates the signup (new location or merge into an existing one, as today).
5. The admin app sends an "activated" push to the user's devices (and an email if they have no active device).
6. Opening the notification shows the locations.

### 3.4 Frost alert

1. `batch` runs as today (`LocationLoop2` → `NotifyAtLocation2`).
2. For each email in the location's `users`:
   - send push to every active device of that email;
   - send the email unless the user is `channels = push` **and** has at least one active device.
3. Opening the notification shows the forecast for that location.

### 3.5 New phone / reinstall

Same as 3.1. The email verification gives a new device token. The old device row is cleaned up later (see 5.4).

### 3.6 Account deletion

1. Settings → "Delete my account", with a confirmation screen.
2. The app calls `DELETE /me`.
3. `mobile-api` immediately deletes the user's devices and pending codes: push stops right away. It **keeps** the `appuser` row and sets `deletionRequestedAt` on it.
4. `mobile-api` creates an entry in the existing `unsubscribe` table (`origin = "app"`), so the admin removes the email from `users` as today, and the remaining app data (5.2).
5. The screen says that email alerts, if any, stop once the request has been processed.

Until the request is processed, the marked `appuser` row tells `batch` and `admin` what to do. Without it, a push-only user with no device would fall back to email alerts, which they never had:

- no push, whatever the channels;
- `channels = push`: no email either, and no "last device lost" email;
- `channels = both`: email alerts continue, as for a website unsubscribe;
- no "activated" notification if a pending signup is validated in the meantime.

- no sign-in in the app: `POST /auth/verify` answers `409` after a correct code, without creating a device or changing the `appuser` row (3.1).

The admin deletes the `appuser` row when processing the request. From then on the user can sign in, and sign up, again as a new user.
6. The existing website unsubscribe page is used as the web link required by Google Play: its *Delete your account and data* section (`unsubscribe.html#delete-account`) names the app and says what is deleted.

## 4. `mobile-api` (new Function App)

### 4.1 General

- Base URL: `https://frostalertmobileapi-c2b0d8h3heamesh9.westeurope-01.azurewebsites.net` (keep it in build config, not hard-coded, so a custom domain can replace it later).
- .NET isolated worker, same conventions as `api` (Table clients named `{tableName}TableClient`, `AppSettings`, Azure Pipelines file).
- JSON in and out. Errors as `application/problem+json`.
- Authenticated endpoints take `Authorization: Bearer <deviceToken>`. A middleware hashes the token, looks it up in `device`, and puts the email and `installId` in the function context. Unknown or revoked token → `401`.
- Language (`fr` / `en`) is sent by the app and stored on the device, for emails and push texts.

### 4.2 Endpoints

All routes start with `/api/v1` (4.7), left out of this document.

| Method and route | Auth | Body | Response | Notes |
|---|---|---|---|---|
| `GET /healthz` | | | `200` | Wakes up the Function App (6.8). Also at `/api/healthz`, without version, for monitoring. |
| `POST /auth/code` | Play Integrity | `{email, lang, userConsent}` | `202` always | Creates a code and sends it by email. Never says whether the email is known. |
| `POST /auth/verify` | Play Integrity | `{email, code, installId}` | `200 {deviceToken}` / `400` / `409` | Max 5 tries per code, then the code is invalidated. Creates or replaces the `device` row for `(email, installId)`. Creates the `appuser` row if missing. `409` (title `Account deletion pending`) when the `appuser` row has `deletionRequestedAt` (3.6): the code is used up, nothing else is written. |
| `PUT /me/device` | Bearer | `{fcmToken, lang, appVersion}` | `204` | Idempotent. `fcmToken` is the Firebase installation ID (FID), which replaces FCM registration tokens. Called after verification, at launch, on `onRegistered`, and by the monthly refresh. Updates `lastSeen`. |
| `DELETE /me/device` | Bearer | | `204` | Logout on this phone. |
| `GET /me/locations` | Bearer | | `200 {locations: [...], pending: [...]}` | Active locations (3.1) whose `users` contain the email, and pending signups made with that email. See 4.4. |
| `GET /me/locations/{id}/forecast` | Bearer | | `200 {location, forecasts}` / `404` | `id` is the location `RowKey`. Checks that the email is in that location's `users`; otherwise `404`. `502` when the weather API fails. `location` is the same object as in `GET /me/locations`; `forecasts` is the same list as in `api` `weather-forecast`. |
| `POST /me/signup` | Bearer + Play Integrity | `{city, zipCode, country, temperatureUnit, lang}` | `201 {signupId}` | Writes `location`, `user` and `signup` rows like `api` `SignUp`, with the email from the token. Sets `appuser.channels = push` if the user has no active location (3.1). |
| `DELETE /me` | Bearer | `{reason?}` | `204` | See 3.6. |

### 4.3 Tables

| Table | PartitionKey | RowKey | Fields |
|---|---|---|---|
| `authcode` | SHA-256 of normalized email | code id (GUID) | `codeHash`, `expiresAt` (10 min), `attempts`, `lang` |
| `device` | normalized email | `installId` | `tokenHash`, `fcmToken`, `lang`, `appVersion`, `createdAt`, `lastSeen` |
| `appuser` | normalized email | `"appuser"` | `channels` (`push` / `both`), `createdAt`, `deviceLostMailAt`, `deletionRequestedAt` (3.6) |
| `ratelimit` | `email:<hash>`, `signup:<hash>` or `ip:<keyed hash>` | time window (e.g. `2026120114`) | `count` |

Normalized email: trimmed, lowercased. The same normalization must be used by `batch` and `admin`.

Device tokens are random 32 bytes, base64url-encoded, and stored only as a hash. The batch needs to find devices by email, so `device` is partitioned by email. A small `devicetoken` index table (PK = token hash) can be added if looking up by token hash with a filter becomes too slow.

### 4.4 Finding locations by email

`validlocation.users` is a comma-separated string, so the lookup scans the table and filters in code. Disabled locations are left out (3.1), like in `batch`. This is acceptable at the current size. If needed later, add an `emaillocation` index table (PK = normalized email, RK = location `RowKey`) kept up to date by `admin`.

A signup is pending as long as its `signup` row exists (`admin` deletes it once processed). Its email is in the `user` row whose `PartitionKey` is the signup's `RowKey`.

### 4.5 Rate limiting and spam protection

- **Play Integrity API** on `/auth/code`, `/auth/verify` and `/me/signup`: the app sends an integrity token in a header, `mobile-api` checks it with Google and rejects requests that do not come from the genuine app. Allow a configurable bypass for debug builds.
  - The app uses a *standard* request and sends the token in `X-Play-Integrity-Token`. Its `requestHash` is the lowercase hex SHA-256 of the UTF-8 route (e.g. `v1/auth/code`, without `/api/`), a line feed, then the exact body bytes sent.
  - `mobile-api` checks the token after the rate limits, so rejected callers do not use up the Play Integrity quota. It requires: the package name, the request hash, a recent timestamp, `PLAY_RECOGNIZED`, and `MEETS_DEVICE_INTEGRITY`. Any failure → `403` (title `Forbidden`, the same whatever failed). Google unreachable, the key missing, or the hourly cap of calls to Google reached → `503`.
  - Calls to Google are capped per hour (`PLAY_INTEGRITY_DECODES_PER_HOUR`), below the daily quota, so that a flood of junk tokens blocks sign-in for an hour, not for the rest of the day. Malformed tokens are refused without calling Google.
  - In the app, a token that may be had later (no network, Google busy) fails the call as a network error; a phone that cannot get one (Google Play missing or out of date) sends the call without it.
  - App settings: `PLAY_INTEGRITY_ENABLED` (on unless `false`; off for local runs and debug builds, and to roll back), `PLAY_INTEGRITY_SERVICE_ACCOUNT_KEY` (base64-encoded JSON key of a service account of the linked Google Cloud project, without IAM roles), optional `PLAY_INTEGRITY_PACKAGE_NAME`.
  - Not a `v2` (4.7): only test builds of the app, from before this check, are refused.
- **Counters** in `ratelimit`: by default 3 codes per hour per email, 20 requests per hour per IP on `/auth/*`. Over the limit → `429` with `Retry-After`.
  - IP addresses are stored only as a keyed hash (HMAC-SHA256): a plain hash of an IPv4 address can be reversed by trying them all. App setting `RATE_LIMIT_IP_HASH_KEY`: a random secret of at least 32 characters. Changing it only restarts the counters. Missing: a random key per instance, with a warning in the logs, so the limit is looser but sign-in works. Local runs do not need it.
- Codes: 6 digits, single use, 10 minutes, 5 tries.
- `/auth/code` always answers `202`, so it cannot be used to check whether an email is subscribed.

### 4.6 Code emails

- Sent directly through Scaleway (same provider and sender identity as `batch`: FrostAlert.net / AlerteGelee.fr depending on `lang`).
- Plain text + HTML, French and English. Subject contains the code, so it is visible in the notification.
- Later (not version 1): an App Link (`https://www.frostalerts.net/app/verify?...`) that opens the app with the code filled in. Requires `https://www.frostalerts.net/.well-known/assetlinks.json` (exact host, with the Play App Signing key fingerprint) and a fallback web page.

### 4.7 Versioning

Phones keep old versions of the app for a long time, so `mobile-api` must keep answering them.

- **Avoid breaking changes.** These are not breaking: a new endpoint, a new optional request field, a new response field (the app ignores unknown fields).
- **Breaking changes**: removing or renaming a route or field, changing a type or a meaning, making a request field mandatory, a new error status that the app must handle.
- A breaking change adds a `v2` route **only for the endpoints it touches**, next to `v1`. Both share the same services and tables. The app may call `v1` and `v2` endpoints at the same time.
- The version is in the code on both sides (`ApiRoutes.cs`, `MobileApi.kt`), not in the base URL: it changes with the models.
- **Retiring a version**: check in `device.appVersion` (devices seen in the last 60 days) that it is no longer used, then answer `410 Gone` on its routes. The app shows "update the app" on `410`. This must be in the first public version, since old versions cannot learn it later.
- A test lists the public routes, so that a change is always deliberate.
- **Exception**: `409` on `/auth/verify` (3.6) was added to `v1` without a `v2`. Apps 0.3.0 and 0.4.0 show their generic error instead of the dedicated message. This is acceptable: sign-in is refused either way, and nothing is created on the server.

## 5. Changes to existing components

### 5.1 `batch`

- New `fcm` sender alongside `smtp` / `scaleway` / `api`, using the FCM HTTP v1 API (service account key in app settings, see 7.1).
- `NotifyAtLocation2`:
  - read `device` and `appuser` rows for each email in `users`;
  - send the push to every **active** device (seen in the last 60 days);
  - keep the email unless `channels = push` and at least one device is active.
- Push payload: short title and body (same formatters as the email subject), data `{locationId}`.
- On FCM `UNREGISTERED` (not any other `404`, such as a wrong project): delete that `device` row.
- **Last device lost**: when a `channels = push` user has no active device left, send **one** email offering to keep alerts by email (switch to `both`) or to unsubscribe. Record that it was sent so it is not repeated.
- **Account deletion requested** (`deletionRequestedAt` set, 3.6): no push; no email for `channels = push`; email kept for `channels = both`.

### 5.2 `admin`

- After `AddValidLocationAsync`: send the "activated" push to every email in `users`.
- After `UpdateValidLocationAsync`: compare `users` before and after, and send the "activated" push only to newly added emails (merge case).
- No "activated" notification for a user whose account deletion is requested (3.6). The find-by-email and app account pages show the request.
- Unsubscribe requests with `origin = "app"` are processed like the others. Processing any unsubscribe request (website, email link or app) also deletes the user's app data (devices, `appuser` row with its deletion marker, pending codes) once the email is left in no location: an email link targets one location, so a user with other locations keeps the app. Their app session is then rejected on next use. The request pages show the origin, to see how much the app is used.
- Optional: show registered devices on the find-by-email page.

### 5.3 `api`, `support`, websites

No change required. The anonymous `weather-forecast` endpoint stays for the website.

### 5.4 Device lifecycle

Firebase does not reliably report uninstalls. The app does the following:

- the app registers again at Firebase and calls `PUT /me/device` about once a month (WorkManager periodic job);
- devices not seen for 60 days are considered inactive by `batch`;
- devices not seen for 270 days are deleted (FCM expires their tokens anyway);
- `UNREGISTERED` answers from FCM delete the row immediately.

## 6. Android app (`mobile-app/android`)

### 6.1 Stack

- Kotlin, Jetpack Compose, Material 3, Navigation Compose.
- Retrofit or Ktor client + kotlinx.serialization.
- DataStore for settings. Device token encrypted with an Android Keystore key.
- Firebase Cloud Messaging. No Firebase Analytics.
- Play Integrity API.
- WorkManager for the monthly registration refresh and retries of `PUT /me/device`.
- `minSdk` 24 (Android 7.0): required by current Navigation Compose (2.10+); the rest of AndroidX is following. `targetSdk` = latest required by Google Play. `compileSdk` = the level required by the current AndroidX libraries (37 at the time of writing), independent of `targetSdk`.
- Core library desugaring enabled (for `java.time` below API 26).
- Android 7.1 and older do not trust the Let's Encrypt root (ISRG Root X1). The current `*.azurewebsites.net` base URL is fine. If `mobile-api` moves to a custom domain, its certificate must chain to a widely trusted root (Azure managed certificates do), or the app must bundle the root through a network security config.
- French and English resources.

### 6.2 Screens

1. **Welcome**: what the app does, "Get started".
2. **Email**: sign up or sign in (the same screen for both), email field, consent checkbox with a link to the legal page, pinned with the button so that the keyboard does not hide it.
3. **Code**: 6-digit field with autofill, resend (with countdown), change email.
4. **Notification permission**: explanation, then the system prompt.
5. **Locations**: list of locations with the next nights' forecast and the threshold. Pull to refresh.
6. **Location detail**: forecast per day, threshold, unit.
7. **Signup**: city, zip code, country, temperature unit.
8. **Pending**: request received, waiting for validation.
9. **Settings**: language, notification state (with a link to system settings if disabled), log out, delete my account, feedback (opens the website form, recorded with source `android-app`), version.

### 6.3 Background and notifications

- `FirebaseMessagingService`:
  - `onRegistered` → enqueue `PUT /me/device`;
  - `onMessageReceived` → show the notification (Firebase does it itself when the app is in the background); tapping it opens the location detail (or the locations list for "activated").
- Notification channels: **Frost alerts** (high importance) and **Account** (default importance).
- If the notification permission is denied, show a banner on the locations screen.

### 6.4 Session

- After `/auth/verify`, store the device token. Every API call sends it.
- `401` from `mobile-api` (account deleted from another phone, or unsubscribe processed by the admin) → the same local cleanup as a logout, without the server call: cancel the registration jobs, unregister from Firebase, clear the notifications shown, clear the session. The welcome screen says the user has been signed out.
- After an account deletion (3.6), the welcome screen says that push has stopped and when email alerts stop.
- `installId`: random UUID created on first launch, kept until uninstall.

### 6.5 Localization

- String resources in `values/strings.xml` (**English, default** for any other system language) and `values-fr/strings.xml`. No hard-coded strings in Compose code. Use `plurals` for counts (nights, locations).
- Dates and numbers are formatted with the current locale (`java.time`, available below API 26 through desugaring).
- By default the app follows the system language. Settings offers a per-app language choice (system / français / English) through `AppCompatDelegate.setApplicationLocales` and `res/xml/locales_config.xml` (native on Android 13+, backported by AppCompat below).
- `lang` sent to `mobile-api` is the language the app is currently displayed in. On any language change, the app calls `PUT /me/device` again so that push texts and emails follow.
- The temperature unit comes from each location (chosen at signup), never from the locale.

### 6.6 App name and store listing

The app uses the same brands as the websites and emails, by language:

| | English (default) | French |
|---|---|---|
| Launcher label (`app_name`) | FrostAlert | AlerteGelee |
| Play Store title | FrostAlert.net | AlerteGelee.fr |

- The Play Store listing is localized (English default listing + French translation), so the store and the launcher show the same brand for a given device language.
- The store title has the domain suffix to stand apart from an existing, unrelated "Frost Alert" app in the store. The icon and colors must also be clearly different from that app.
- The launcher label and the notification header follow the **system** language. They can differ from the in-app language only when the user picks a per-app language different from the system one. This is accepted.
- The `applicationId` is **`net.frostalerts.app`** (reverse of the `frostalerts.net` domain used for App Links). It does not depend on the language and can never change once published. The same id is registered in Firebase, the Play Console and the API key restriction (7.1).
- The debug build uses `applicationIdSuffix = ".debug"`, so it installs next to the release build. `net.frostalerts.app.debug` is registered as a second Android app in the Firebase project.

### 6.7 Visual design

The app follows the look of the website (Bootstrap 5.3 defaults, snowflake favicon, unDraw illustrations), adapted to Material 3.

- **Colors**: Material 3 scheme generated (Material Theme Builder) from the website's primary blue `#0d6efd` as seed. The ice blue `#8bb7f9` used in the website illustrations is the tertiary color, used for illustrations and frost highlights.
- **Dynamic color** (Material You, wallpaper-based): off. The app always shows its brand colors.
- **Dark theme**: light and dark schemes from the same seed. The app follows the system setting.
- **Typography**: Material 3 default type scale with the system font (Roboto), like the website's system font stack. No bundled font.
- **App icon**: a thermometer below zero and a snowflake, from the website hero illustration (`site-11ty/src/assets/asset/frost-alert-hero.svg`), in dark ink on the ice blue `#8bb7f9`. Adaptive icon (foreground + background layers) and a monochrome layer for Android 13+ themed icons. It must be clearly different from the existing "Frost Alert" app icon (6.6).
- **Notification small icon**: the website snowflake (`site-11ty/src/assets/asset/favicon.svg`), white on transparent.
- **Illustrations**: the unDraw illustrations already used on the website (same license), on the Welcome, Pending and empty screens, with the ice blue accent.
- **Frost nights**: on the locations and detail screens, nights at or below the threshold are highlighted with the tertiary color **and** a snowflake icon, never by color alone (accessibility).
- All colors, type and shapes live in `ui/theme/` (`Color.kt`, `Type.kt`, `Theme.kt`). Screens never use hard-coded colors.

### 6.8 Backend wake-up

The Function App stops when idle, so the first call can take several seconds. The app calls `GET /healthz`, without waiting for the answer:

- when it comes to the foreground (launch, or return from another app such as the user's email);
- when a new user taps "Get started", so that the backend is ready by the time the email is typed.

Not more than once a minute, and errors are ignored: the next real call reports them.

## 7. Security and privacy

- In `batch` and `mobile-api`, the keys of table requests (which can be an email address) are hidden from the dependency tracking of Application Insights.
- A location's keys are never shown to the user and are not needed by the app.
- The forecast endpoint checks that the location belongs to the caller.
- Codes and device tokens are stored only as hashes, IP addresses only as keyed hashes (4.5).
- Logs never contain codes, device tokens or full Firebase installation IDs.
- The Google Play data safety form must declare: email address, approximate location (city), device identifiers (Firebase installation ID), used for app functionality only.
- Account deletion is available in the app and on the web (3.6).
- The privacy policy is part of the website legal page (`site-11ty`, `legal.njk`, both languages), linked from the settings and the email screen. When the app collects or keeps new data, update it together with the data safety form.

### 7.1 Firebase

- The Firebase project is owned by the maintainer's personal Google account.
- `google-services.json` (project identification) is not committed: it is git-ignored in `mobile-app/android/app/` and the release pipeline gets it from an Azure DevOps secure file. Restrict its API key to the Android app (package name + signing certificate) and to the Firebase APIs in the Google Cloud console.
- The FCM service account key (secret) is stored in the app settings of `batch` and `admin` only, never in the repository. `mobile-api` does not send push and does not need it.
- Give the service account only the role needed to send messages (Firebase Cloud Messaging API Admin), not project owner.

## 8. Delivery order

1. `mobile-api` skeleton: `/auth/code`, `/auth/verify`, rate limiting, Scaleway email, tables.
2. App: email and code screens, session storage.
3. `GET /me/locations` + forecast endpoint; app locations screens (existing users can use the app at this point).
4. FCM: `PUT /me/device`, `fcm` sender in `batch`, notification handling in the app.
5. Signup in the app + "activated" push from `admin`.
6. Push-only channel logic and last-device email in `batch`.
7. Account deletion, Play Integrity, Play Store listing and data safety form.

## 9. Open questions

- Trademark check before publishing: search "Frost Alert" / "FrostAlert" and "Alerte Gelée" / "AlerteGelee" in TMview (EUIPO) and INPI, and check that no "AlerteGelee" app already exists in the store (6.6).
## 10. Out of scope

- Switching from email + push to push only from the app settings (existing users keep both).
- App Links (after version 1): domain `www.frostalerts.net` (the extra "s" is intended), path `/app/...`. Code entry with autofill is enough for version 1.
- Adding or removing locations from the app. Users with a valid location who want another one go through the website and admin.
