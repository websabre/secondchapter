# K · System states

**Covers:** the four app-wide states that take over the whole screen. Before this slice none of them existed
(audit section 6, "App-wide"):
- no internet, or the service isn't answering, when the app opens;
- maintenance;
- an app too old to run (forced update);
- signed out because the session ended.

All screens use the design system (`lib/ui/`). Telugu copy needs native review (`apps/mobile/lib/l10n/glossary.md`).

## Flow

```text
App opens ─ GET /v1/status ─┬─ can't reach it ──────────── K1 No internet  /  K2 Not answering ─ Try again ─ (start again)
                            ├─ minAppVersion > this app ── K4 Please update ─ Update on Play Store
                            ├─ maintenance ─────────────── K3 Maintenance ─ Try again ─ (start again)
                            └─ ok ─ language, sign-in, app lock, Home (as before)

Back in the foreground (at most once a minute) ─ GET /v1/status ─ maintenance or too old ─ K3 / K4
                                                                ─ can't reach it ─ stay where you are

Any request ─ 401 ─ refresh ─┬─ refused (token_invalid, token_reused) ─ K5 Please sign in again ─ Sign in
                             ├─ account_inactive ─ sign-in (as before)
                             └─ no network or server error ─ stay signed in; the screen shows its own error
```

## Behaviour and API changes in this slice

**API:** commit ef4cda5 adds `minAppVersion`, `maintenance` and `maintenanceUntil` to `GET /v1/status` (UI
decision 3), set by the operator (`docs/deploy.md`). **No new dependency:** the store link uses `url_launcher`,
added in slice J.

| # | Change | Why |
| --- | --- | --- |
| K-1 | **Status first.** The app reads `/v1/status` before anything else when it opens, and again when it comes back to the foreground (at most once a minute). | UI decision 3 |
| K-2 | **No internet at start** shows "No internet connection" with Try again. Before: a member with a saved session was sent to the phone-number screen, as if signed out, though the session was still saved. | Audit, app-wide; one task per screen |
| K-3 | **Server not answering at start** (5xx, as during a deploy) shows "We can't reach Second Chapter", saying it is on our side, with Try again. | Plain words; "reasons, not silence" |
| K-4 | **Maintenance** shows "We're doing some work on Second Chapter", that the profile, matches and chats are safe, and "We expect to be back by {day, time}" when the operator set an end. Try again starts over; coming back to the app tries again by itself. | UI decision 3 |
| K-5 | **Forced update:** when this app is older than `minAppVersion`, "Please update the app" with **Update on Play Store**. It opens the Play Store app, or the Play Store web page. If neither opens, a banner says how to find it. Nothing else in the app works until it is updated. Update comes before maintenance when both apply, because it is the one thing the member can do. | UI decision 3 |
| K-6 | **Session ended:** when the server refuses the saved session (expired, or used from another phone), "Please sign in again" says why in one line and that nothing is lost. **Sign in** opens the phone-number screen. Before: the member landed on the phone-number screen with no word of why. | Audit, app-wide: "Expiry signs the member out silently" |
| K-7 | **A server error or no network while refreshing the session no longer signs the member out.** Before: any refresh failure other than no network, including a 500, cleared the session. Now only a refusal (401) does. | Bug found while building K-6; members shouldn't lose their session because the server had a bad moment |
| K-8 | A suspended or deleted account (`account_inactive`) still goes straight to sign-in, without K5's "nothing is lost", which wouldn't be true. | Don't claim what isn't so |

**Not in this slice:**
- **In-app offline banner.** Seeing that the phone went offline while using the app needs a connectivity plugin
  (`connectivity_plus`, BSD-3). Without one, each screen already shows "No internet connection" with Try again when
  a request fails (slices C to J), and chat keeps unsent messages as "Not sent. Tap to try again" (decision 4).
  Raised as K-Q1.
- **Maintenance turned on mid-session** is noticed when the app next opens or comes back to the foreground, not
  while the member stays on one screen. During maintenance the API keeps answering, so nothing breaks in the
  meantime.

## Screens

Each is one full screen with the language button at the top. There's no back button: there is nowhere to go back
to. A large icon, a heading, a short body and one main button. The heading and body are read aloud when the screen
appears (live region).

### K1 No internet (`stage-offline`)

- icon: no Wi-Fi;
- "No internet connection";
- "Second Chapter needs the internet. Check that mobile data or Wi-Fi is on, then try again.";
- **Try again** (`system-retry`): starts over. While it checks, the button shows it is busy.

### K2 Not answering (`stage-unreachable`)

- icon: cloud off;
- "We can't reach Second Chapter";
- "This is on our side, not your phone. Please try again in a few minutes.";
- **Try again** (`system-retry`).

### K3 Maintenance (`stage-maintenance`)

- icon: build;
- "We're doing some work on Second Chapter";
- "The app is closed for a short while. Your profile, matches and chats are safe.";
- when an end is set: "We expect to be back by {day, time}." (`maintenance-until`), in India time;
- **Try again** (`system-retry`).

### K4 Please update (`stage-update`)

- icon: system update;
- "Please update the app";
- "This version of Second Chapter no longer works. Update it from the Play Store to carry on. Your profile, matches
  and chats stay as they are.";
- **Update on Play Store** (`update-open-store`);
- if the store can't be opened: banner (`update-store-fallback`, read aloud) "Open the Play Store app and search for
  Second Chapter."

### K5 Please sign in again (`stage-session-expired`)

- icon: lock clock;
- "Please sign in again";
- "For your safety, you were signed out on this phone. Your profile, matches and chats are kept.";
- **Sign in** (`session-sign-in`): the phone-number screen.

## Strings

| Key | English | Telugu (needs native review) |
| --- | --- | --- |
| `offlineTitle` | No internet connection | ఇంటర్నెట్ కనెక్షన్ లేదు |
| `offlineBody` | Second Chapter needs the internet. Check that mobile data or Wi-Fi is on, then try again. | Second Chapterకు ఇంటర్నెట్ అవసరం. మొబైల్ డేటా లేదా Wi-Fi ఆన్‌లో ఉందో చూసి, మళ్లీ ప్రయత్నించండి. |
| `unreachableTitle` | We can't reach Second Chapter | Second Chapterను చేరుకోలేకపోతున్నాం |
| `unreachableBody` | This is on our side, not your phone. Please try again in a few minutes. | ఇది మా వైపు సమస్య, మీ ఫోన్‌ది కాదు. కొన్ని నిమిషాల తర్వాత మళ్లీ ప్రయత్నించండి. |
| `maintenanceTitle` | We're doing some work on Second Chapter | Second Chapterలో కొంత పని చేస్తున్నాం |
| `maintenanceBody` | The app is closed for a short while. Your profile, matches and chats are safe. | యాప్ కొద్దిసేపు మూసి ఉంది. మీ ప్రొఫైల్, మ్యాచ్‌లు, చాట్‌లు సురక్షితంగా ఉన్నాయి. |
| `maintenanceUntil` | We expect to be back by {when}. | {when} లోపు తిరిగి వస్తామని అనుకుంటున్నాం. |
| `updateTitle` | Please update the app | దయచేసి యాప్‌ను అప్‌డేట్ చేయండి |
| `updateBody` | This version of Second Chapter no longer works. Update it from the Play Store to carry on. Your profile, matches and chats stay as they are. | Second Chapter యొక్క ఈ వెర్షన్ ఇక పని చేయదు. కొనసాగడానికి Play Store నుండి అప్‌డేట్ చేయండి. మీ ప్రొఫైల్, మ్యాచ్‌లు, చాట్‌లు అలాగే ఉంటాయి. |
| `updateButton` | Update on Play Store | Play Storeలో అప్‌డేట్ చేయండి |
| `updateStoreFallback` | Open the Play Store app and search for Second Chapter. | Play Store యాప్ తెరిచి Second Chapter కోసం వెతకండి. |
| `sessionExpiredTitle` | Please sign in again | దయచేసి మళ్లీ సైన్ ఇన్ చేయండి |
| `sessionExpiredBody` | For your safety, you were signed out on this phone. Your profile, matches and chats are kept. | మీ భద్రత కోసం, ఈ ఫోన్‌లో మిమ్మల్ని సైన్ అవుట్ చేశాం. మీ ప్రొఫైల్, మ్యాచ్‌లు, చాట్‌లు అలాగే ఉన్నాయి. |
| `sessionSignIn` | Sign in | సైన్ ఇన్ చేయండి |

"Try again" reuses `tryAgain`.

## Shared pieces (design system)

- **`StepPage`** gains an optional `icon` (shown large above the heading) and `announce` (heading and body form a
  live region). The system states use both; no other screen changes.
- **`AppStore`** (`lib/services/app_store.dart`): opens the Play Store listing, `market://` first, then the web
  page. A seam like `PhoneDialer`, so tests replace it.
- **`appVersion`** and **`appPackageId`** (`lib/app_version.dart`): constants. A test fails if they drift from
  `pubspec.yaml` or the Gradle `applicationId`, so no plugin is needed to read them.

## Accessibility

- The heading and body are announced when a state appears.
- Every button has a label, and is at least 48 dp tall.
- At 200% text the body scrolls and the button stays at the bottom.

## Tests

- **`test/system_states_test.dart`** (new):
  - no internet at start shows K1, and keeps the saved session; Try again goes on to Home once the network is back;
  - a 503 at start shows K2;
  - maintenance shows K3 with the end time; Try again after it ends goes on;
  - an older app shows K4; the button opens the store; with no store, the fallback banner;
  - update wins over maintenance;
  - the states speak the member's chosen language; maintenance shows before sign-in too;
  - a refused refresh shows K5, clears the session, and Sign in opens the phone-number screen;
  - a 500 on refresh keeps the session;
  - coming back to the foreground with maintenance on shows K3; with the status unreachable, the member stays;
  - version comparison (`1.0.0` against `1.0.1`, `1.10.0`, `0.9.9`);
  - `appVersion` matches `pubspec.yaml`; `appPackageId` matches the Gradle `applicationId`.
- **`test/ui/screens/k_system_golden_test.dart`** and **`k_system_a11y_test.dart`:** every state, in English and
  Telugu, at 100% and 200% text.

## Questions for the owner

- **K-Q1, in-app offline banner.** Add `connectivity_plus` (BSD-3-Clause, from the Flutter community) for a banner
  "You're offline" across the app, or keep each screen's own error with Try again (today)?

## Screenshots

- `K/screens-en-100.jpg` and `K/screens-te-200.jpg`: the 7 goldens in order: K1 no internet; K2 not answering;
  K3 maintenance, without and with an end time; K4 please update, and with no store; K5 please sign in again.

**Checked on the emulator against the local API**, as Lakshmi (`9000000001`), with the `AppStatus` settings set by
a compose override that isn't committed:
- maintenance on, ending 12:00 UTC: K3 said "We expect to be back by Today, 5:30 PM." (India time). With it off,
  Try again went on to Suggestions;
- airplane mode, app reopened: K1. Airplane mode off, Try again: Suggestions, still signed in;
- `minAppVersion` 9.0.0 set while the app was in the background: on coming back, K4. **Update on Play Store**
  opened the Play Store app. It wasn't signed in, and there's no listing yet;
- the local API is back to its defaults.

**Found and fixed while checking:** in the Telugu goldens, K1 to K4 came out in English, because the status was
read before the saved language. The language is read first now; a test covers it.

**Not done on the emulator:** K2 (a 5xx from the API) and K5 (a refused session). Both are covered by
`system_states_test.dart`.

**For the native reviewer:** at 200%, the Telugu titles take four lines. They fit, and the body scrolls above the
button.

## Demo script

**Before you start:** the local stack must be running. Sign in as Lakshmi, `9000000001`, code `123456`. To change
the settings, add `AppStatus__Maintenance`, `AppStatus__MaintenanceUntil` and `AppStatus__MinAppVersion` to the
`api` service in a compose override, then `docker compose ... up -d api`.

1. Set `AppStatus__Maintenance=true` and `AppStatus__MaintenanceUntil` to an hour from now (UTC). Reopen the app:
   "We're doing some work on Second Chapter", with the time in India time.
2. Tap Try again: the same screen, because maintenance is still on.
3. Set maintenance back to `false` and restart the API. Tap Try again: Suggestions.
4. Turn on airplane mode and reopen the app: "No internet connection". Turn it off and tap Try again: Suggestions,
   still signed in.
5. Set `AppStatus__MinAppVersion=9.0.0`, restart the API, and leave the app for a minute. Come back to it: "Please
   update the app". Tap **Update on Play Store**: the Play Store opens.
6. Remove the override and restart the API.
7. Switch to Telugu on any of these screens: they follow the language button.
