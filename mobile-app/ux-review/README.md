# FrostAlert Android app: screens and scenarios for UX review

Status: app version 0.4.0, December 2026. Screenshots taken on a small Android 16 phone (720 × 1280, 320 dpi) with **synthetic data** (`alex@example.com`, sample cities).

Screenshots re-taken after the website alignment (dark top bar, Bootstrap colors, type and corners from [`design-tokens.md`](design-tokens.md), unDraw illustrations). The "Things we noticed" below were written before it: those about the illustrations and the red banner are done.

## What we would like from you

The app works, and every screen and error state below is real. We would like you to look at the screens and tell us how to make them more polished: layout, hierarchy, wording, feedback while something is loading, empty and error states, and consistency between screens. Each section ends with **"Things we noticed"**. These are starting points, not a full list. Questions are welcome too.

Constraints to keep in mind:

- Android only, built with Material 3 (Jetpack Compose). Material components and patterns are easy for us. Fully custom widgets cost more.
- Colors come from the website's brand blue `#0d6efd`, with an ice blue `#8bb7f9` for frost highlights. Dynamic (wallpaper) colors are off. Light and dark themes follow the phone.
- System font (Roboto). No custom fonts.
- English (default) and French. French strings are often 15–30 % longer.
- Frost days must never be shown by color alone (accessibility). Today we use the ice-blue background **and** a snowflake icon.
- App name: **FrostAlert** in English, **AlerteGelee** in French.

## 1. What the app does

FrostAlert sends a free alert when the weather forecast shows frost at the user's location. The website and the email alerts already exist. The app adds **push notifications** and shows the **forecast** for the user's locations.

The people who use it:

- **Existing subscribers** already get email alerts for one or more locations. They sign in with their email and see their locations right away. They then get both email and push.
- **New users** have no location yet. They sign in, choose a location, and wait while a person checks and approves the request. They get alerts by push only.

There are no passwords. Sign-in is by email and a 6-digit code sent to that email.

## 2. Screen map

```mermaid
flowchart TD
    W[Welcome] --> E[Email]
    E --> C[Code]
    C -->|account being deleted| DP[Deletion pending]
    DP --> E
    C --> N[Notification permission<br/>first time only]
    N --> H{Home}
    C -->|already asked| H
    H -->|has locations| L[Locations list]
    H -->|request waiting| P[Pending]
    H -->|nothing yet| NL[No location]
    NL --> S[Signup form] --> P
    L --> D[Location detail]
    L --> ST[Settings]
    P --> ST
    NL --> ST
    ST --> DA[Delete account] -->|done| W
    ST -->|log out| W
    PUSH([Frost alert push]) --> D
    ACT([Request approved push]) --> L
```

All screens:

| # | Screen | Shown when |
|---|---|---|
| 1 | Welcome | Not signed in. May show a "signed out" message on top. |
| 2 | Email | "Get started" was tapped. |
| 3 | Code | A code was sent. |
| 3e | Deletion pending | Correct code, but the user deleted their account recently and the deletion is not finished yet. |
| 4 | Notification permission | First sign-in, only if notifications are not allowed yet. |
| 5 | Home: locations list | At least one active location. |
| 5i | Home: pending / no location | A request is waiting for approval, or there is nothing yet. |
| 6 | Location detail | A location was tapped, or a frost alert push was opened. |
| 7 | Signup form | "Choose a location", from the No location screen. |
| 8 | Settings | Gear icon on Home. |
| 9 | Delete account | From Settings. |

Outside the app: the Android permission prompt, the app's system notification settings, the browser (terms of use, weather credit) and the push notifications themselves.

---

## 3. Welcome

Purpose: say what the app does and start sign-in.

| Default | After account deletion | After the session ended |
|---|---|---|
| ![](screenshots/01-welcome.png) | ![](screenshots/01b-welcome-after-deletion.png) | ![](screenshots/01d-welcome-session-ended.png) |

Scenarios:

- **First launch**, or after **Log out**: the default screen. There is no message after a log-out.
- **After deleting the account**: the message explains that push has stopped and that email alerts stop once the request is processed.
- **Session ended**: the app was signed out without the user doing anything there. They deleted the account from another phone, or unsubscribed by email or on the website, or an admin removed their data. Shown the next time the app talks to the server.

Things we noticed:

- With a message on top, the "Get started" button is pushed **below the fold** on a small phone.
- ~~The illustration is a plain snowflake in a circle. The website uses unDraw illustrations that could be reused.~~ Done: the website's hero illustration.
- The "signed out" messages look like a passive info card. Should they be a dismissible banner, a snackbar, or a dialog?

## 4. Email

Purpose: get the email address and consent to the terms. The app sends a 6-digit code to that address.

| Empty | Fields missing | Filled | Sending |
|---|---|---|---|
| ![](screenshots/02-email-empty.png) | ![](screenshots/02b-email-errors.png) | ![](screenshots/02c-email-filled.png) | ![](screenshots/02e-email-sending.png) |

Server errors after tapping "Send the code":

| No connection | Too many attempts | App not verified | Server error |
|---|---|---|---|
| ![](screenshots/02d-email-error-network.png) | ![](screenshots/02d-email-error-429.png) | ![](screenshots/02d-email-error-403.png) | ![](screenshots/02d-email-error-500.png) |

Scenarios:

- Invalid email, or terms not accepted → errors under the field and under the checkbox.
- **No connection** (offline, or the server is not reachable).
- **Too many attempts**: too many codes asked for this email or from this network. The message gives the wait time in minutes.
- **App not verified**: Google Play could not confirm this is the genuine app. Usually Google Play or the app is out of date, or the app was installed from outside the Play Store.
- **Server error**: anything else.
- The app never says whether an email is already known. A code is "sent" in every case. This is deliberate, for privacy.
- The first call after a quiet period can take several seconds while the server wakes up.

Things we noticed:

- While sending, the button just fades. There is no spinner or "Sending…" text, and on a slow first call it looks frozen. Only the Delete account screen shows a spinner.
- Server errors appear as red text above the button. Field errors use the Material field style. There are two different error styles on one screen.
- "Read the terms of use" sits apart from the checkbox. A link inside the checkbox label may be clearer.
- The error text for "Please accept the terms of use" is not aligned with the field error above it.

## 5. Code

Purpose: enter the 6-digit code from the email. The code is valid for 10 minutes, with up to 5 tries. Six digits, typed or pasted, confirm automatically.

| Empty | Wrong or expired code | Code resent |
|---|---|---|
| ![](screenshots/03-code-empty.png) | ![](screenshots/03b-code-invalid.png) | ![](screenshots/03d-code-resent.png) |

| No connection | Too many attempts | Deletion pending |
|---|---|---|
| ![](screenshots/03c-code-error-network.png) | ![](screenshots/03c-code-error-429.png) | ![](screenshots/03e-deletion-pending.png) |

Scenarios:

- **Wrong or expired code**: error under the field. After 5 wrong tries the code stops working and the user has to ask for a new one. The message is the same, so the user can't tell why.
- **Resend**: available after a countdown ("Send a new code (54 s)"), then "A new code has been sent."
- **Change email address**: back to the Email screen.
- **No connection / too many attempts / server error**: same messages as on the Email screen.
- **Deletion pending**: the user deleted their account and is signing in again before the deletion is finished. A dedicated screen with only "Back".
- The email never arrives (spam folder, typo). Today the only way out is resend or change email. There is no help text.

Things we noticed:

- The old "invalid code" message **stays** when a new error appears (see "Too many attempts": two red messages stacked).
- The disabled "Send a new code (54 s)" is easy to miss. The countdown could be clearer.
- No hint about checking the spam folder.
- A code field with six separate boxes (common pattern) could be considered.
- Deletion pending is a dead end with a single "Back" button and no illustration, unlike the other full-screen states.

## 6. Notification permission

Purpose: explain why the app needs notifications before Android shows its own prompt. Shown once, on Android 13 and later, and only if the permission is not granted yet. Older Android versions allow notifications by default.

| Our explanation | Android prompt |
|---|---|
| ![](screenshots/04-notification-permission.png) | ![](screenshots/04b-system-permission-prompt.png) |

Scenarios:

- **Allow** → Home.
- **Not now**, or **Don't allow** in the Android prompt → Home with a yellow warning banner (see 7.4). We never ask again from this screen.
- Later, the user can turn notifications on or off in the phone settings. The app checks every time Home or Settings comes back on screen.

Things we noticed:

- The text says "You still receive your alerts by email." That is true for existing subscribers but **wrong for new users**, who get push only. Wording needs to depend on the user, or be neutral.
- "Not now" suggests we will ask again later, but we don't.

## 7. Home

Title "My locations", with a gear icon for Settings. Pull down to refresh. The content depends on what the user has.

### 7.1 Locations list

| Top | Scrolled (°F location and weather credit) |
|---|---|
| ![](screenshots/05-home-locations.png) | ![](screenshots/05b-home-scrolled.png) |

- One card per location: name, alert threshold, a summary line ("Alert expected: Tuesday, Dec 22" or "No alert expected in the coming days"), then the minimum temperature for the next 3 days.
- Days at or below the threshold: ice-blue background + snowflake.
- Each location has its own unit (°C or °F), chosen at signup. It does not depend on the phone language.
- Tapping a card opens the detail screen.

Things we noticed:

- Nothing shows that a card can be tapped (no chevron, no "See 7 days").
- Today's date is shown as a weekday. "Tonight" or "Today" may read better.
- "Alert expected: Tuesday, Dec 22" lists only the first frost day, even when there are several.
- Cards are large: on a small phone fewer than two fit on screen.
- The weather credit (required by the data provider) sits loose at the bottom.

### 7.2 Loading and errors

| Loading | Load failed | Refresh failed (old data kept) |
|---|---|---|
| ![](screenshots/05h-home-loading.png) | ![](screenshots/05g-home-load-failed-500.png) | ![](screenshots/05e-home-refresh-failed.png) |

| One forecast failed | App version too old |
|---|---|
| ![](screenshots/05c-home-forecast-error.png) | ![](screenshots/05f-home-outdated.png) |

Scenarios:

- **First load**: a spinner, then the list.
- **Load failed** (no connection or server error): message + "Try again", nothing else.
- **Refresh failed**: the error and "Try again" appear **above** the list that was already loaded.
- **One forecast failed**: each location loads its forecast separately. One card can show "The forecast is not available right now" (weather service down) or the no-connection message, while the others are fine.
- **App version too old**: the server no longer accepts this version. The message asks to update from Google Play.

Things we noticed:

- "App version too old" uses the same layout as a network error, with a "Try again" button that can never work. It probably deserves its own screen with a button to Google Play.
- Refresh errors push the list down. A snackbar or a small banner may be lighter.
- The loading state is a lone spinner. A skeleton of the cards could feel faster.
- Card errors are long red text inside the card.

### 7.3 Pending and no location

| Location + pending request | Only a pending request | No location yet |
|---|---|---|
| ![](screenshots/05i-home-mixed.png) | ![](screenshots/05i-home-pending.png) | ![](screenshots/05i-home-none.png) |

Scenarios:

- **Pending**: the request was sent and is waiting for a person to approve it. When it is approved, the user gets a push ("activated"). Opening it shows the list with the new location.
- A request may also be **merged** into an existing location (same town). For the user the result is the same: the location appears.
- A request that is never approved stays pending forever. There is no timeout or message.
- **Mixed**: a user with locations can also have pending requests, shown in a section under the list.
- **No location**: a new user, or one whose locations were all disabled.

Things we noticed:

- The Pending screen does not say how long approval usually takes.
- The pending card has no date ("sent 2 days ago") and no way to cancel or edit.
- ~~No location and Pending reuse the same snowflake illustration as Welcome.~~ Done: each has its own unDraw illustration.

### 7.4 Notifications turned off

| Light | Dark |
|---|---|
| ![](screenshots/05j-home-notifications-denied.png) | ![](screenshots/10b-dark-home.png) |

Shown when notifications are not allowed, or when only the "Frost alerts" channel is turned off in the phone settings. "Open settings" opens the phone's notification settings for the app:

![](screenshots/08c-system-notification-settings.png)

Things we noticed:

- The banner uses the error color and is very loud, especially in dark mode. It is a warning, and the user may have chosen this on purpose.
- It cannot be dismissed, and it stays on top of the list.

## 8. Location detail

Purpose: the 7-day forecast for one location: minimum and maximum per day, frost days highlighted.

| Light | Scrolled | Dark |
|---|---|---|
| ![](screenshots/06-location-detail.png) | ![](screenshots/06b-location-detail-scrolled.png) | ![](screenshots/10c-dark-detail.png) |

Scenarios:

- Opened from a card, or from a **frost alert push**.
- Pull to refresh. Forecast errors show as on Home.
- The location was removed or disabled meanwhile, or the push is for a location the user no longer has → back to the list without a message.

Things we noticed:

- No summary at the top ("Frost expected Tuesday and Wednesday").
- The threshold line looks like a section title.
- The maximum temperature is shown but plays little part in frost decisions. Is it useful?
- Nothing tells the user why they were sent back to the list when the location disappeared.

## 9. Signup form

Purpose: a new user chooses where they want frost alerts. Country and unit are pre-filled from the phone's region (here a US phone → United States, °F). The email cannot be changed.

| Empty | Required fields | Error | Sending |
|---|---|---|---|
| ![](screenshots/07-signup-empty.png) | ![](screenshots/07b-signup-required.png) | ![](screenshots/07c-signup-error-429.png) | ![](screenshots/07d-signup-sending.png) |

Scenarios:

- City and country are required. Postal code is optional.
- Errors from the server use the same messages as elsewhere (connection, too many attempts, app not verified, server error).
- Success → Home shows the Pending state.

Things we noticed:

- The screen title is "Frost alerts", which does not say what the screen is for ("Choose a location"?).
- City and country are free text, with no suggestions, so typos or ambiguous towns are only caught by the person approving.
- The note "We will set up your alerts soon…" sits under the button, small and easy to miss.
- No spinner while sending (same as Email).

## 10. Settings

| Notifications off | Scrolled | Notifications on |
|---|---|---|
| ![](screenshots/08-settings-notifications-off.png) | ![](screenshots/08b-settings-scrolled.png) | ![](screenshots/08d-settings-notifications-on.png) |

Contents: signed-in email, language (same as the phone / English / Français), notification state with a link to the phone settings, Log out, Delete my account, app version.

Scenarios:

- **Language**: changes at once. Push and email texts follow the chosen language.
- **Log out**: immediate, **no confirmation** → Welcome.
- **Delete my account** → confirmation screen.

Things we noticed:

- A flat list of sections separated by lines. Could follow the usual Android settings layout.
- Log out (outlined button) and Delete my account (red text) look very different although both are account actions.
- No link to help, the website, the privacy policy or the terms.

## 11. Delete account

| Confirmation | Error | Deleting |
|---|---|---|
| ![](screenshots/09-delete-account.png) | ![](screenshots/09b-delete-account-error.png) | ![](screenshots/09c-delete-account-busy.png) |

Scenarios:

- Push stops right away on all of the user's phones. Email alerts (existing subscribers only) stop once a person has processed the request.
- Error → message, the user can retry.
- Success → Welcome with the "account deleted" message (section 3). Other phones signed in with the same email are signed out the next time they open the app.
- Signing in again before the request is processed → "Deletion pending" (section 5).

Things we noticed:

- The text says "Your account **is** deleted…" before the user confirms. It should read as a consequence ("will be").
- No typed confirmation or second step for a destructive action. Is a single red button enough?

## 12. French

| Welcome | Home | Settings |
|---|---|---|
| ![](screenshots/11-fr-welcome.png) | ![](screenshots/11b-fr-home.png) | ![](screenshots/11c-fr-settings.png) |

All screens exist in French. Dates use the French format ("mardi 22 déc."). Please check that layouts hold with the longer French text.

## 13. Dark theme

| Welcome | Home | Detail |
|---|---|---|
| ![](screenshots/10-dark-welcome.png) | ![](screenshots/10b-dark-home.png) | ![](screenshots/10c-dark-detail.png) |

## 14. Outside the app (not captured)

**Push notifications.** Not captured: sending them needs the production push service.

| Notification | Channel (importance) | Opens |
|---|---|---|
| Frost alert. Title: the city ("Lyon"). Text: the same line as the alert email subject. One notification per location, replaced by the next one. | "Frost alerts" (high) | Location detail |
| Request approved. Title: "Frost alerts activated". Text: "You will be notified before frost in Grenoble." | "Account" (default) | Locations list |

The small icon is the snowflake in white. The app icon is the white snowflake on the brand blue (visible in the system settings screenshot above).

**Emails.**

- 6-digit code: the code is in the subject so it can be read from the notification.
- A one-time email when a push-only user has had no active phone for 60 days, offering to switch to email alerts or unsubscribe.

## 15. Edge cases summary

| Situation | What the user sees |
|---|---|
| No connection anywhere | "No connection to the server…" inline, with retry where it makes sense |
| Server slow after a quiet period | Several seconds of waiting. Only some screens show progress. |
| Too many attempts | "Too many attempts. Try again in N minutes." |
| App not from Google Play, or Google Play out of date | "Could not confirm that this app comes from Google Play…" |
| App version too old | "This version of the app no longer works. Update it from Google Play." |
| Signed out from elsewhere | Welcome + "Your session in the app has ended…" |
| Account deleted, signing in again too soon | Deletion pending screen |
| Notifications refused, or frost channel turned off | Yellow warning banner on Home, state in Settings |
| Location removed while open | Back to the list, no message |
| Request never approved | Pending forever |
| Same email on two phones | Both get alerts, each is signed in separately |
| New phone or reinstall | Sign in again with email and code |
| Phone unused for 60 days | Stops getting push. Push-only users get one email (see 14). |
| Phone language other than English or French | App in English |

## 16. Out of scope for now

- Adding, editing or removing locations from the app (done on the website).
- Switching an existing subscriber to push only.
- Opening the app straight from the code email (planned later).
