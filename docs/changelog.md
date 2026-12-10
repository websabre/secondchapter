# Changelog

## Backups: Cloudflare R2 and the staging key (2026-12-10)

- Offsite backups go to Cloudflare R2, one bucket and token per environment (owner decision). Setup steps in
  `docs/railway.md`; `backup.env.example` filled in for R2.
- Staging's age key generated on the owner's laptop; the public key is on the `backup` service. Encrypt in the
  image and decrypt on the laptop tested.

## CI fixes: Railway deploys, promo-site lockfile, mobile contrast (2026-12-09)

- **Staging deploy:** the Railway CLI's `redeploy` failed with the project token ("No deployment found for service"
  for admin). New `infra/scripts/railway-deploy.sh` deploys through the Railway GraphQL API with the same token and
  waits for each deployment; `ci.yml` and `release.yml` use it. `backup` is skipped until it has been deployed once.
- **Promo site:** `package-lock.json` regenerated with the npm in Node 24 (CI's), which wants the nested
  `@emnapi/core` and `@emnapi/runtime` entries. No version changes.
- **Mobile:** the children-count options read "1 child" and "2 children" (Telugu ఒకరు, ఇద్దరు; native review
  pending, glossary). A bare "1" failed the text-contrast check on Linux, where a single thin glyph is mostly
  anti-aliased pixels, and was terse for a screen reader. Goldens that show the count were updated. 1,230 tests
  pass on macOS and on Linux (Flutter 3.50.1).

## API reference page and admin health fix (2026-12-09)

- **API reference:** Swagger UI at `/docs` (with `/` redirecting there) over the existing `/openapi/v1.json`, on
  outside Production (`OpenApi:Ui` overrides). New dependency `Swashbuckle.AspNetCore.SwaggerUI` 11.0.1, MIT
  licence, no dependencies of its own. The OpenAPI contract is unchanged.
- **Health probes answer without sign-in.** The admin's fallback staff policy had turned `/health/live` and
  `/health/ready` into redirects to the login page. Railway's health check failed on that, while `curl -f` checks
  had hidden it. Both endpoints now allow anonymous callers in both apps, and `smoke.sh` requires a 200 from the
  admin.
- **Tests:** 172 API, 195 unit and 50 admin, all passing. Four are new: docs on and off, and the admin probes
  answering without sign-in.

## Hosting on Railway (2026-12-09)

Owner decision: staging and production move from Coolify on an India-region VPS to Railway, region Singapore. No
application code changed.

- **New:** `docs/railway.md`. It covers:
  - one project with environments `staging` and `production`;
  - services `api`, `admin`, `postgres`, `valkey` and `backup` (cron), plus a private `documents` bucket;
  - each service's settings, and why the API stays at one replica;
  - the setup steps, the open decisions, and every Railway assumption still to verify.
- **Variables:** `infra/railway/{api,admin,valkey,backup}.env.example` use the app's own configuration names. The
  Coolify compose file and the staging and production env examples are removed; the local stack is unchanged.
- **Migrations:** they run as the API's pre-deploy command (`dotnet SecondChapter.Api.dll migrate`). The one-shot
  `migrate` container is gone from deployments.
- **Workflows:**
  - `ci.yml` redeploys the Railway staging services with the CLI (api, smoke test, then admin and backup).
  - `release.yml`, target `production`:
    - keeps the second-person approval;
    - checks that CI passed for the commit and moves the `production` tag;
    - redeploys api with the Railway CLI, smoke-tests `/v1/status` for the exact version, then redeploys admin and
      backup.
  - The Coolify webhook steps are removed.
- **Backups:** the backup image runs as a Railway cron job and uploads to a bucket at another provider. New
  `infra/scripts/railway-restore.sh`, with modes `list`, `drill` and `restore`, and a monthly drill checklist in
  `docs/ops/backup-restore.md`. Tested locally: a backup uploaded to a stand-in S3 server, then a drill and a real
  restore from it.
- **Rules:** the CLAUDE.md data-location rule now says production is hosted in Singapore. The spec, go-live,
  security checklist and architecture docs are updated to match.
  - New go-live blockers: B6, the public copy still says "data stays in India", which counsel must reword; and B7,
    the Railway plan for private images.

## iOS-4: ready for TestFlight (2026-12-08)

- **Release workflow:** `release` target `ios` builds, tests, archives with Xcode's automatic signing (an App Store
  Connect API key, no certificate files), checks the compiled app for test-mode copy, and uploads to App Store
  Connect for TestFlight. It builds against staging or production (`api` input). Production stays blocked until
  App Attest exists (new open question).
- **App:** the forced-update screen says "App Store" on iPhone and opens the listing (`APP_STORE_ID`). The
  attestation error names both stores. The iPhone plan screen links to the privacy policy and the terms of use, as
  App Review requires. iPhone renewal wording corrected to "every month" (Apple renews by calendar month); terms
  version 2 was not deployed yet, so it stays 2.
- **iOS project:** privacy manifest (`PrivacyInfo.xcprivacy`), one 1024 × 1024 icon (placeholder, no iPad sizes),
  launch screen in the page colour, `ExportOptions.plist`.
- **Docs:** `docs/ios-release.md` (the owner's Apple steps), `docs/store/app-store-listing.md`,
  `docs/store/app-privacy.md`. The Play data-safety draft now names the identity-check selfie and ID photo.
- **Tests:** 5 new (App Store wording on the update screen, store links, bundle ID matches the Xcode project, terms
  link, no Apple links on Android). `tool/check_release_copy.py` reads iOS archives. Checked locally: an unsigned
  release archive builds and passes the copy check.

## iOS-3: buying Plus through Apple on iPhone (2026-12-07)

- **iPhone plan screen:** shows Apple's own price for each product Apple knows, and buys with Apple's sheet (StoreKit
  2). The member's ID goes with the purchase. The signed purchase goes to `/v1/billing/apple/verify`, and the app
  finishes it with Apple only after the server accepts it. Also: **Restore purchases**, Ask to Buy ("waiting for
  approval"), and renewals or interrupted purchases delivered quietly while signed in. **Stop renewal** opens Apple's
  subscription settings. Razorpay is never offered on iPhone.
- **iPhone terms** follow `plan-terms.md`, "On iPhone": Apple renews and refunds, and deleting the account does not
  stop Apple. **Terms version raised to 2** (`BILLING_TERMS_VERSION=2`; set it on staging and production with this
  release). Android wording unchanged.
- **Delete account:** when a plan renews through Apple, the screen and the confirm dialog warn first, and on iPhone
  link to Apple's settings. The "renewal stops at once" line is hidden for those plans, since it would not be true.
- **Fix (all phones):** the plan screen would have crashed on an Apple plan, which has a renewal date but no renewal
  price. It now says "Renews on {date}". On Android, a plan bought on iPhone says where to stop it.
- **Dependencies:** `in_app_purchase_storekit` and `in_app_purchase_platform_interface` (Flutter team, BSD-3; free).
  The iOS part only, so Android gets no Google Play Billing.
- **Strings:** 21 new keys in English and Telugu (Telugu needs native review; listed in `lib/l10n/glossary.md`).
- **Tests:** 16 new widget tests (`test/apple_purchase_test.dart`). Flutter 1225, unit 195, API 170 (version 1 is now
  refused at checkout) and admin 48, all passing. The iOS simulator build passes. No API contract change.

## iOS-2: Apple in-app purchase on the API (2026-12-06)

- **New:** `POST /v1/billing/apple/verify` (member) records a StoreKit 2 purchase or a restored one, and
  `POST /v1/billing/apple/notifications` (Apple's server notifications, version 2) handles renewals, renewal on or
  off, expiry, refunds and revocations. Each is checked against Apple's certificate chain: Apple Root CA - G3,
  bundled and pinned by fingerprint. Each transaction and each notification is applied once. A purchase made for
  another account is refused. Sandbox purchases (TestFlight, App Review) record no money.
- **Contract (additive):** `appleProductId` on each plan; `store` (`razorpay` or `app_store`) on the current plan.
  Admin payments gain `store` and `storeEnvironment`.
- **Fixes for Apple plans:** one-tap cancel, admin refunds and account deletion leave App Store plans alone, since
  only Apple can cancel or refund them. Deleting an account with an Apple plan now completes instead of retrying.
  The admin console shows "App Store" and no refund button for those payments.
- **Migration** `AppleInAppPurchase` (additive): `store` on payments and subscriptions, `store_environment` on
  payments, and an index on `subscriptions.gateway_subscription_id`. It applies on a clean database and from
  `StaffManagement`.
- **Config:** `APPLE_IAP_ENABLED` (off), `APPLE_BUNDLE_ID`, `APPLE_ACCEPT_SANDBOX`, `APPLE_PRODUCT_PLUS_*`. Docs:
  `docs/billing/apple-iap.md`, plus the "On iPhone" section of `docs/billing/plan-terms.md`.
- **Tests:** 20 unit (signature, chain, markers, tampering, amounts, domain rules) and 12 API tests. In total:
  unit 195, API 170 and admin 48, all passing.

## iOS-1: the app runs on iPhone (2026-12-06)

- **Scope change (owner):** iOS is in the MVP, through TestFlight, with Apple in-app purchase for Plus. CLAUDE.md,
  `docs/spec.md` and `docs/go-live.md` updated; new `docs/ios.md`; owner items in `docs/open-questions.md`.
- **App (`apps/mobile/ios`):** bundle ID `com.secondchapter.app`, iPhone only, iOS 15+. Permission texts for photos,
  camera and Face ID in English and Telugu (Telugu needs native review). Photo screens are hidden in the app
  switcher and covered while recording or mirroring (`SecureScreenGuard` on the existing `second_chapter/secure`
  channel). No Dart behaviour change.
- **Tests:** the end-to-end sign-up passes on the iPhone 17 Pro simulator against the local API (code accepted in
  1.8 s, onboarding done in 3.3 s). The test was updated for the consent checkbox (slice A) and the Suggestions
  landing (slice D). Flutter: 1209 pass; analyzer clean.
- Not yet: Apple in-app purchase (iOS-2, iOS-3), signing and TestFlight (iOS-4). No TestFlight build before iOS-3.

## Web slice W: promo site redesign (2026-12-06)

- **Promo site (`apps/web`)** now uses the app's design system, token set A "Teal and marigold", so the site and the
  app look like one product. Presentation only: same sections, facts, consent text, API contract, CSP and lazy
  Turnstile. No new dependency.
- Hero in two columns, with three facts and a decorative drawing of a Chapter Card. The Reveal Ladder is shown as four
  rungs. The ten promises are a card grid. The FAQ has a chevron. The header has a join link on wide screens.
- Waitlist form: the field at fault is marked `aria-invalid` and focused; the status shows in a banner with an icon
  and words. The city list follows the language button.
- New strings (`hero.fact.*`, `card.verified`, `ladder.*`); `how.*.title` lose their number prefix. Telugu needs
  native review.
- Favicon and share image in teal. Tests: `tests/tokens.test.mjs` (WCAG contrast for 19 pairs) and new build checks.
  Screen doc: `docs/ui/screens/W-promo-site.md`.

## docs: go-live guide (2026-12-06)

- `docs/go-live.md`: everything between today and real members, in order. It covers the blockers still to build,
  the infrastructure to provision, the tech stack, accounts and keys, production configuration, security gates,
  Play release, legal items, operations readiness, a phased plan, a launch-day checklist, and the owner's decisions.

## Pilot-ending reminder (2026-12-06)

- **API:** a daily job, `pilot-ending` (10:00 IST). Within 7 days of `FEATURE_FREE_PLUS_UNTIL`, while free Plus is
  on, it sends each live member one in-app notice, `pilot_ending`, which opens the plan screen. Nothing is sent
  without a date, before the window, after the end, or to paused or dormant members. Owner decision I-Q2. No
  migration; no contract change (a new notification type). Tests: 4 cases in `PilotEndingTests`.
- **App:** the notice reads "Free Plus is ending soon. See the date and the prices after it. Nothing is charged
  unless you choose a plan". In the last 7 days the plan screen's banner counts down: "Free Plus ends in 3 days,
  on {date}", then "tomorrow" and "today". Tests: 5 cases in `plus_test.dart` and `billing_test.dart`. No golden:
  the text depends on today's date, and the banner itself is unchanged.

## Mobile: string clean-up (2026-12-06)

- Removed 18 strings that no screen reads any more from the English and Telugu files. They're listed in
  `apps/mobile/lib/l10n/glossary.md`. No visible change; all goldens unchanged.

## Mobile slice K: System states (2026-12-06)

- The app reads `/v1/status` when it opens, and again when it comes back to the foreground (at most once a
  minute). Guide: `docs/ui/screens/K-system-states.md`.
- **No internet** or **not answering** at start: a full screen with Try again. Before: a member with a saved
  session landed on the phone-number screen as if signed out.
- **Maintenance:** a full screen that says the profile, matches and chats are safe, with the expected end in India
  time when set. Try again, or coming back to the app, starts over.
- **Please update:** when the app is older than `minAppVersion`. It opens the Play Store, with a fallback line if
  that can't be opened. This screen comes before maintenance when both apply.
- **Please sign in again:** when the server refuses the saved session (expired, or used from another phone). Before:
  silent sign-out. A suspended or deleted account still goes straight to sign-in.
- **Fix:** a server error (5xx) while refreshing the session no longer signs the member out.
- `StepPage` gains `icon` and `announce`. New `AppStore` seam, and `appVersion` and `appPackageId` constants, each
  with a test against `pubspec.yaml` and Gradle. No new dependency.
- 28 goldens and 7 accessibility checks. 24 new tests (`test/system_states_test.dart`).

## API: minimum app version and maintenance on /v1/status (2026-12-06)

- `GET /v1/status` adds `minAppVersion` (oldest Android app version allowed, or null for any), `maintenance` and
  `maintenanceUntil` (shown only while maintenance is on and the time is ahead). `status` stays `ok` during
  maintenance. UI decision 3, for slice K. Additive; OpenAPI updated.
- Set by the operator: `APP_MIN_VERSION`, `APP_MAINTENANCE`, `APP_MAINTENANCE_UNTIL` (env examples and staging
  compose). A malformed version stops the API at start. Procedure in `docs/deploy.md`.
- Tests: 6 new cases in `HealthAndStatusTests`.

## Mobile: call buttons for 112 and 1930 (2026-12-06)

- Staying safe: each helpline keeps its number and purpose as text, with a **Call 112** / **Call 1930** button under
  it. The button opens the phone app with the number filled in; the member presses call. It never calls by itself.
  Owner decision J-Q2.
- When the phone has no app that can dial, the number is copied and a banner says so.
- New dependency: `url_launcher` (BSD-3-Clause). The Android manifest declares the `tel` intents it queries.
- Tests: 2 new cases in `support_test.dart` (the dialler gets the number; the fallback copies it). New golden
  `j5-safety-copied`; the J5 goldens updated.

## Mobile: My reports names who was reported (2026-12-06)

- Each report card is titled with the reported member's first name, with the reason and the date under it. Once
  they have asked to delete their account it says "A member who has left". Owner decision J-Q1. Test in
  `support_test.dart`; J goldens updated.

## API: the reported member's first name in My reports (2026-12-06)

- `GET /v1/reports` and the `POST /v1/reports` reply add `reportedFirstName`, the reported member's first name. They
  are the reporter's own report list and reply, so no one else ever receives it. It is null once that member has
  asked to delete their account. Owner decision J-Q1. Additive; OpenAPI updated. Tests: 2 new cases in
  `ChatSafetySupportTests`.
- **Note:** a report is deleted together with the reported member's account (foreign key `ON DELETE CASCADE`). So
  the null name shows only in the 24 hours before deletion completes; after that the report leaves the reporter's
  list. Raised as J-Q3.

## Mobile slice J: Support and safety (2026-12-06)

- **Help and support** lists your requests for help as cards: topic, ticket number, status (Waiting for us,
  Answered, Closed), "Asked on …", and "We reply by …", or that a late request was passed to the person in charge.
  Guide: `docs/ui/screens/J-support-safety.md`.
- **Ask for help** is its own screen: large topic choices (none chosen at first) and a message. Send asks for both
  if missing. Then a page with the ticket number and when we reply, and **Done**.
- **A request** reads as a conversation, with the reply box while it is open; a closed one offers Ask for help.
- **Staying safe** (new): five tips and the helplines 112 and 1930.
- **Report sheet:** large reason choices (none chosen at first), a note, and "Also block" as a switch. After sending,
  the sheet says where the outcome will appear, and **Done** closes it. A failed report keeps the sheet and the
  choice.
- **My reports:** cards with Checking or Decided, the due time or the outcome in words, and **Ask support about
  this**, which opens Ask for help with Safety chosen.
- Loading, error with Try again, and empty states on all three lists. Before: a spinner that never stopped on
  failure.
- New component `CaseCard` with `CaseStatusPill`. The screens moved to `lib/features/support/`, re-exported from
  `messaging_screens.dart`. No API change.
- 68 goldens and 17 accessibility checks. 10 new widget tests (`test/support_test.dart`); `messaging_test.dart` and
  `discovery_test.dart` updated for the added steps.

## Mobile: free Plus says the reply guarantee comes with paid plans (2026-12-06)

- During the pilot, What you have now shows "25 suggestions a day" and "The reply guarantee comes with paid plans."
  The reply promise and its clause appear only with paid plans (owner decision I-Q1). Test in `plus_test.dart`;
  pilot goldens updated.

## API: no reply guarantee with free Plus (2026-12-06)

- While Plus is free for everyone, `GET /v1/billing/plans` leaves `reply_guarantee` out of each plan's `unlocks`. No
  one is paying, so there is nothing to refund. A member still on a plan they paid for keeps it. Owner decision I-Q1.
- New field `replyGuaranteeOnPaidPlans` (additive) says whether paid plans include it, so the app can say so.
- Outside the pilot nothing changes. OpenAPI updated. Tests: 2 new cases in `BillingTermsTests`.
- Pilot length decided (8 weeks from the first real members; `FEATURE_FREE_PLUS_UNTIL`, not in code). A reminder 7
  days before the end is designed in `docs/billing/plan-terms.md` and not built yet.

## Mobile slice I: Plus (2026-12-06)

- **Choose, then pay.** Each plan is a card with its price, GST included and the renewal in words. Nothing is chosen
  at first; the pinned Pay button names the amount and the renewal. Guide: `docs/ui/screens/I-plus.md`.
- **What Plus adds** is listed once; **the live count** is a banner (a warning at 0). A member who isn't yet verified
  is told Plus adds nothing until the badge, not "no profiles match".
- **Our reply promise** in three short lines, using the server's numbers. All eight clauses stay under Before you
  pay.
- **A running plan** shows when it renews and for how much. **Stop renewal** is one tap, with "You keep Plus until
  {date}, and nothing more is charged." **Help with a payment** opens Support.
- **Pilot:** "Plus is free for everyone until {date}" from `pilotEndsAt`, or "during the pilot" without a date.
- Payment results are banners, and the page scrolls back so they are seen. A failed load offers Try again (before,
  it spun forever).
- Payment still goes through `PaymentLauncher` (Razorpay; decision 2). No new component or dependency.
- 64 goldens and 16 accessibility checks. 9 new widget tests (`test/plus_test.dart`); `billing_test.dart` updated
  for the choose step and the title "Plus".

## API: pilot end date on the plan screen (2026-12-06)

- `GET /v1/billing/plans` adds `pilotEndsAt`: the planned end of the free-Plus pilot, from the new optional setting
  `Features:FreePlusUntil` (`FEATURE_FREE_PLUS_UNTIL`). It is set only while Plus is free for everyone and the date
  is ahead, otherwise null. It is information only and doesn't end the pilot. Additive; checkpoint 1, decision 3.
- The env examples leave it empty (TODO(owner): pilot length). OpenAPI updated. Tests: 4 new cases in
  `BillingTermsTests`.

## Mobile: picker copies deleted from the phone (2026-12-06)

- The photo and document pickers copy each chosen file into the app's cache, and the app never deleted those copies,
  so a decree or death certificate stayed on the phone after upload (found while checking slice H). Now the app
  deletes them as soon as it has read the file, before the preview, and again on app start, sign-out and account
  deletion, for a pick that was interrupted.
- file_picker's own `clearTemporaryFiles()`; image_picker has none, so `sweepImagePickerCopies` removes only its
  `scaled_*`, `<uuid>/` and `<uuid>…` entries and leaves the rest of the cache alone.
- On the emulator: start removed the slice B demo decree and four photo copies; after a real gallery pick, the cache
  was already empty while the preview showed.
- Tests: `test/picker_cache_test.dart` (3), and the sign-out and delete tests check the clear. No API change.

## Mobile slice H: Me and settings (2026-12-06)

- **Me is grouped into sections**: Your profile, Safety and help, Settings, Account. Each row has an icon, and its
  state is in words ("Language · English", "Paused") (decision 11). Guide: `docs/ui/screens/H-settings.md`.
- **Notifications** says where updates appear and what we tell you about. It has no switches: there are no phone
  notifications yet. **Language** has its own screen.
- **Who sees what** can be reached from Me.
- **Pause** asks first and lists what happens. Turning it off is one tap.
- **A copy of your data** opens a readable summary (counts and dates; the phone shown as `•••• 0001`) instead of raw
  JSON. **Share as a file** warns first, then deletes the file. share_plus's copy is deleted when you leave the
  screen (decision 5).
- **Delete my account** opens a screen with what happens (hidden at once, deleted within 24 hours, can't be undone,
  renewal stops, payment records kept without name or number), then asks once more. **Keep my account** backs out.
- New components: `SectionHeading`, `SwitchRow`. `SectionRow` gains `icon` and `destructive`.
- New dependencies: `share_plus` and `path_provider` (BSD-3-Clause). No API change.
- 60 goldens (`d0-me-tab` regenerated for the new Me) and 15 accessibility checks. 9 new widget tests
  (`test/settings_test.dart`); `privacy_test.dart` and `sign_in_test.dart` updated where the flow gained a step.

## Mobile slice G: Chat (2026-12-06)

- **Your message appears at once** as Sending…, then Sent, then Seen. Guide: `docs/ui/screens/G-chat.md`.
- **Offline or a server error:** the message stays in the conversation as "Not sent. Tap to try again". The retry
  reuses its `clientKey`, so it can never arrive twice (decision 4).
- **A refused message** shows its reason in a banner just above the box, and your text goes back into the box.
- **A received message about money or investments** has a warning banner above it, with Report.
- **Report or block** in the chat's top bar opens a sheet; Block asks first and returns to the tabs.
- Messages are grouped by day with their times; **Show earlier messages** loads older pages; loading, error,
  empty and ended states.
- New components: `ChatComposer`, `DayDivider`. `PrimaryButton.expand`. No API change.
- CI runs `flutter test` with `TZ=Asia/Kolkata`, because goldens show local times.
- 40 goldens and 10 accessibility checks. 10 new widget tests (`test/chat_test.dart`); one existing test updated for
  the refusal copy.

## Mobile slice F: Requests (2026-12-06)

- **Each request is a card**: first letter, name, what it is in words ("Is interested in you", "Asks to share family
  name and phone number", …), a status pill, and a dated history ("Today, 10:05", "1 Dec, 10:00"), with "Open
  until {date}" while it is open. Guide: `docs/ui/screens/F-requests.md`.
- **Answers say what they do**: "Yes, I'm interested too" or "Agree to share", then "No, thank you", which now asks
  first and says what the other person sees. A line after each answer says what happened, with Open chat.
- **States:** loading, error with Try again (before, the spinner never stopped), empty per tab with See
  suggestions, and **Show more** for the next page (before, only the first 25 were shown). An already-answered
  request says so instead of failing.
- From a notification, Requests now has Back.
- New components: `SegmentTabs`, `RequestCard`, `InitialAvatar` (shared with `ChatRow`). No API change.
- 52 goldens and 13 accessibility checks. 10 new widget tests (`test/requests_test.dart`), 1 updated.

## API: Chats ordered by latest activity (2026-12-06)

- `GET /v1/matches` now lists matches by most recent activity: the newest message, or when the match was made if
  there is none yet. Before, the newest match came first. The fields are unchanged; only the order changes. Owner
  decision on open question E-Q1. No migration; it uses the existing `(MatchId, SentAt)` index.
- OpenAPI summary updated. Test: `The_list_puts_the_most_recent_activity_first`.

## Mobile slice E: Matches and the Reveal Ladder (2026-12-06)

- **Chats** rows show the newest message ("You: …" when it's yours), its time, the unread count and "Asks to share
  more". A new match says "Say hello. Chat is always free." Rows show the first letter of the name, not a photo,
  because the tab has no secure flag. Guide: `docs/ui/screens/E-matches.md`.
- **The match screen** leads with the person: their photo at the open step, card, and every answer they share,
  each with its question. **Chat** is pinned.
- **Reveal Ladder:** each step says what it shows and its state in words, with one action (Share, Agree or Stop
  sharing). A step that can't open yet names the step before it.
- **Stop sharing and End this match now ask first** and say what happens; before, one tap acted. Block uses the
  design-system dialog, with the same keys.
- **States:** Chats loading, error with Try again, and empty with See suggestions. An ended match says so.
- New components: `ChatRow`, `LadderStep`. `showConfirmDialog` takes `confirmKey`; `ProfileCard` takes `photoKey`.
- 52 goldens and 13 accessibility checks. 7 new widget tests in `test/matching_test.dart`, and 2 updated.

## API: Chats list previews (2026-12-06)

- `GET /v1/matches` items gain `lastMessage` (`text` cut to 120 characters, `sentAt`, `mine`; null before the
  first message) and `unread` (messages from the other member not yet seen). Additive; approved in UI checkpoint
  1, decision 3. The list order is unchanged.
- OpenAPI updated. Tests: `MatchListPreviewTests` (no message yet, each side's view and unread, reading clears it,
  long text cut, outsiders see nothing).

## Mobile slice D: Discovery (2026-12-05)

- **The bottom bar is Suggestions, Requests, Chats, Me**, and the app opens on Suggestions, with a compass for
  Suggestions instead of a heart. Guide: `docs/ui/screens/D-discovery.md`.
- **Updates** replaces the floating bell: a labelled button in every tab's top bar, read as "Updates, 3 new".
- **Suggestions** are vertical cards with Interested, **Not now** ("Not now hides {name} for 3 months") and
  Report. A filter summary sits under the heading.
- **See full card:** each answer with its question, then the same actions.
- **Filters:** a live count of the people who fit, from the new preview endpoint; age from/to steppers instead of
  the slider; languages and the optional community can now be chosen.
- **States:** needs badge (with Start verification), paused, empty (with Change filters), loading, and error with
  Try again.
- Existing tests that use Me now open the Me tab first (`openMe`), since the app opens on Suggestions.
- 68 goldens and 17 accessibility checks. 16 new widget tests (`test/discovery_test.dart`).

## API: filter count preview (2026-12-05)

- New `POST /v1/discovery/filters/preview`: the same body as `PUT /v1/discovery/filters`, returns `{ "count": n }`.
  A number only. Nothing is saved. Same rules as the suggestions (verified, active in 14 days, strict and mutual
  filters, same state). Needs the badge. Rate-limited per member (`RateLimits:member-filter-preview`, default 60
  per 10 minutes). Additive; approved in UI checkpoint 1, decision 3.
- OpenAPI updated. Tests: `FilterPreviewTests` (count matches what saving shows, nothing saved, badge needed,
  validation, rate limit).

## Mobile slice C: Profile (2026-12-05)

- The profile screens are rebuilt from the design system. Guide: `docs/ui/screens/C-profile.md`.
- **My profile** shows each part's state in words (Done, Not filled in yet, Needs a change, Waiting for review,
  Nothing added yet), "N of 4 parts filled in" and "Add the rest when you are ready." A loading error offers Try
  again.
- **The Chapter Card** is one question per screen, "Question N of M", with **Who sees this** and Change under each
  answer. Marital status is always shown and says why. "What matters most" switches off the other choices at 5.
- **See it as a match sees it:** a new screen shows your own card at steps 0 to 4 of the Reveal Ladder, from the
  server's own projection.
- **Photos** go through a preview (Use this photo, Take again or Choose again). Delete asks first. A photo that
  isn't approved shows the reason and an appeal.
- **The one line** has its own Who sees this, and its review state in a banner.
- **Details:** the city is picked from a sheet, and the languages are large tick rows. Each field says who sees it.
- New components: `OptionList`, `PickerField`, `SectionRow`, `RungChooser`, `ModerationBanner` and `FieldRow`.
- 76 goldens and 19 accessibility guideline checks.
- No API change. The app now calls `GET /v1/me/profile/preview`, which already existed.

## Mobile slice B: Clear-to-Match (2026-12-05)

- The verification flow is rebuilt from the design system. Guide: `docs/ui/screens/B-clear-to-match.md`.
- **Why we check:** a new first screen with four promises.
- **Consent:** one unticked box, as in slice A.
- **"Step N of 4"** across verification.
- **Photo tips**, and a **preview with Take again** before any photo or PDF is sent.
- **"Ready to send"** lists what has been added.
- **In review** shows three plain steps and promises no time (an open question). There's a Close button.
- **Rejected:** shows the reason, then an Appeal button. The appeal is its own screen.
- **Back** on a local step goes one step back instead of leaving the flow.
- A loading error offers Try again.
- **Badge text** is "Marital status verified", on the approved screen and on Me.
- **Test mode can't reach production** (checkpoint 1, decision 9):
  - the photo-check picker shows only when the server reports the `fake` provider and the app isn't a
    production build;
  - production builds leave its code and copy out entirely;
  - `tool/check_release_copy.py` proves it on the built APK in CI, and on the bundle in the release workflow;
  - any other provider leads to a person check until its capture SDK exists.
- New components `UploadSlot`, `FilePreview` and `QuoteCard`.
- 80 goldens and 20 accessibility guideline checks.
- No API change. The app now reads `provider`, which was already in the identity session response.

## Mobile slice A: first run and sign-in (2026-12-05)

- Language, Welcome (new: four trust points), phone, code, consent, name, gender, date of birth, the fingerprint
  offer and unlock, rebuilt from the design system on one shared layout (`StepPage`). Guide:
  `docs/ui/screens/A-first-run.md`.
- **Consent:** one unticked box now turns Continue on, and a loading error offers Try again.
- **"Step N of 4"** on consent, name, gender and date of birth.
- **Onboarding progress** is kept in encrypted storage on the phone and resumes after a restart. It is cleared
  on Finish, on sign-out and on deletion.
- **A one-time offer** to lock the app with the fingerprint or screen lock, after the first sign-in on a phone
  that has one.
- **Fix:** turning the app lock on failed silently, here and on the Me screen, because the unlock prompt had an
  empty reason.
- Sending errors (WhatsApp failed, wait, offline) now show as a banner, and only a bad number marks the phone
  field. The +91 prefix is always visible.
- 48 new goldens (12 screens, English and Telugu, 100% and 200% text). New Telugu copy is listed in the glossary
  for native review.
- No API change.

## Mobile design system (2026-12-05)

- Token set A, "Teal and marigold", chosen at checkpoint 2. It lives in `apps/mobile/lib/ui/tokens.dart`, and
  `lib/ui/theme.dart` replaces `lib/theme/app_theme.dart`. The existing screens use the new theme now. Their layout
  and behaviour are unchanged until their slice.
- Noto Sans and Noto Sans Telugu (Regular and SemiBold, SIL OFL) are bundled.
- 22 components in `lib/ui/components/`, a hidden gallery (`flutter run -t lib/main_gallery.dart`), and 88 goldens
  (English and Telugu, 100% and 200% text). Guide: `docs/ui/design-system.md`.
- New copy: the "Marital status verified" badge and its explanation, "Not sent. Tap to try again", the step and
  stepper labels, the Reveal Ladder progress, photo captions, and "Age from" and "Age to". Telugu needs native
  review (`apps/mobile/lib/l10n/glossary.md`).
- No API or behaviour change.

## Staff management (2026-12-05)

- Admin console **Staff** page (admins only): add a person with a role, change roles, remove or give back access,
  unlock, reset the authenticator, reset the password. Nobody can do these to their own account, so an admin
  always remains.
- New staff and password resets get a one-time password, shown once and never stored, logged or put in a URL. After
  the authenticator step the person must choose their own password before the console opens.
- Removing access switches the account off (`staff.users.disabled_at`) rather than deleting it, because audit
  records refer to it. Sign-in is refused with the same message as a wrong password, and open sessions end within
  5 minutes. Migration `StaffManagement`.
- "Change my password" for every staff member.
- Audit actions: `staff.created`, `staff.role_changed`, `staff.disabled`, `staff.enabled`, `staff.2fa.reset`,
  `staff.password.reset`, `staff.password.changed`.

## Local demo accounts (2026-12-05)

- `seed-demo` creates four verified demo members in Hyderabad, with a match, a chat and a pending like. It runs
  automatically in the local Docker stack.
- `Otp:DemoCode` gives the listed demo numbers the fixed code 123456. It is allowed only in Development and Testing;
  staging and production refuse to start with it set.
- Guide: `docs/local-testing.md`.

## Privacy decisions (2026-12-05)

Owner's starting proposals for counsel, now built.
- **Verification documents are deleted at decision time**, on rejection as well as approval. An appeal needs a
  fresh upload: the app shows the upload rows and keeps "Appeal" off until the document is back.
  `DOCUMENTS_REJECTED_RETENTION_DAYS` is removed. The sweep job is a backstop for any decided case that still
  has files after an hour.
- **Payment records are kept after account deletion**, detached: `payments.member_id` becomes null and
  `detached_at` is set. Unpaid attempts are deleted. Detached records are deleted after
  `RETENTION_ACCOUNTING_RECORDS_YEARS` (8, TODO(CA)). The admin Billing page shows "Deleted account". Migration
  `AccountingRecords`.
- **Data export, format version 2:** adds matches (by reference), the member's own messages (decrypted, up to
  10,000), requests sent and received (with no sender on received), payments with the terms version, plans,
  and a "not included" list. Other members' data and moderation notes are never in it.
- **Docs:** privacy page (app section: documents, deletion and payment records, backups, export, Sentry in the
  EU as processing outside India), Data safety ("community" under race and ethnicity and religious beliefs),
  runbook, security checklist, open questions.

## Plan terms (2026-12-04)

- **Prices, GST included:**
  - Plus monthly is ₹399 and renews automatically until stopped;
  - Plus week is ₹99 and is one-off.
- **Before payment** the plan screen shows every clause, filled with the real price: renewal, the 3-day
  reminder, stop at any time, refunds, the reply guarantee and what deletion means.
- **Terms are versioned.** Checkout refuses an out-of-date version, and each payment records the version it
  was made under. Migration `PlanTerms`.
- **Pilot: Plus is free for everyone** (`FEATURE_FREE_PLUS_FOR_ALL`). The plan screen says so and checkout is
  closed.
- **Renewal reminder** in the app 3 days before each monthly renewal. It opens the plan screen with the date
  and amount.
- **Fixed: deleting an account now cancels a running Razorpay subscription** before any data is removed.
  Before this, a deleted member could have kept being charged.
- **Reply guarantee:**
  - at least 3 different people contacted, none of whom replied;
  - the suggested remedy is one more period free (pre-filled in the admin console), or a full refund if
    the member prefers;
  - once per paid period.
- Policy: `docs/billing/plan-terms.md`.

## M9 — Pilot (2026-12-03)

- **Analytics funnel:** waitlist, then sign-up, verification sent, verified, first match, first message,
  first payment. It stores only daily counts, never a person.
- **Alerts** to one chat webhook:
  - OTP and payment failures;
  - rejected webhooks;
  - job backlog;
  - disk;
  - verification waiting over 48 hours;
  - overdue reports.
  Each is de-duplicated hourly, and the admin console can send a test alert.
- **Daily health report** at 08:00 IST, posted to the channel and kept in the console.
- **In-app feedback:** asked 3 days after joining, then at most monthly. Anonymous unless the member opts
  in. Also under Me, then "Send feedback". In Telugu and English.
- **Admin:** Operations page (funnel, reports, test alert) and Feedback page.
- **Android release:** signing from a key file or CI secrets, so a store build without a key fails. R8 with
  Razorpay rules, and an obfuscated build.
- **Manual `release` workflow:** promote a staging-verified version to production and smoke-test it; build
  the signed Play bundle.
- **Docs:** operations runbook for reviewers and support, the 10-person pilot dry-run checklist, store
  listing texts (English and Telugu), the Data safety draft, and placeholder store graphics.
- **The 10-member journey from sign-up to payment and deletion** runs as an automated test.

## M8 — Hardening (2026-12-03)

- **Deletion proven end to end.** A test scans every table, the object store and Valkey after deleting a
  fully populated member. This found and fixed notifications left behind with the deleted member as the
  actor.
- **Pause and resume.**
- **Consent records**, with withdrawal. Withdrawing verification consent erases the documents.
- **Data export stub** (`GET /v1/me/export`, limited to 3 a day).
- **Daily data-retention job**, with proposed periods.
- **Rate limits everywhere:** global per member and per IP, plus per-action limits.
- **Bounded database connection pools.** The load test showed connection exhaustion. Twice pilot scale now
  runs at a read p95 of 15 ms with no errors.
- **Nightly encrypted backups** (`pg_dump`, then `age`, then an offsite bucket), with a restore drill and its
  log.
- **Accessibility pass** on 12 screens in two languages at 200% text, with fixes to the chat and support
  layouts.
- **Automated release check**, security checklist and breach-response runbook.
- **App:** a "Privacy and your data" screen.

## M7 — Payments (2026-12-03)

- Plans (placeholder prices, off by default behind feature flags):
  - Plus monthly, which renews through a Razorpay subscription;
  - Plus week, a one-off order.
- The plan screen shows the price, what unlocks and how many live profiles match, all before payment.
  Chat with matches is listed as always free. Stopping renewal is one tap, and paid days are kept.
- Checkout needs an idempotency key. Payments are confirmed by signature, and webhooks are verified and
  de-duplicated, so a payment activates only once.
- Admin Billing page: payments, refunds (admin only), free extensions, and the reply-guarantee report of
  paying members with no reply in 14 days. Every action is audited.
- Plus raises daily suggestions from 10 to 25.

## M6 — Chat, notifications, safety and support (2026-12-02)

- Chat:
  - free for every match, real time over SignalR with a Valkey backplane;
  - message bodies encrypted at rest;
  - idempotent sends and seen receipts.
- Early chat blocks money requests, UPI or bank details and handles. Investment and escort talk is flagged
  and reviewed.
- Notifications come only from live members, and each opens its item. A bell with an unread count is in
  the app.
- Report and block everywhere. The admin queue has a 24-hour deadline and outcomes the reporter sees. A
  Suspended status was added.
- Support tickets have numbers and a stated response time. Unanswered tickets escalate to a named owner.

## M5 — Matching (2026-12-02)

- Up to 10 curated suggestions a day with strict, mutual filters. Results stay in the search city's state.
- Only verified members active in the last 14 days are shown, with last-active and reply rate.
- Like or pass, matches, the request tracker (sent, seen, accepted, declined, expired) and the four-rung
  Reveal Ladder with mutual consent and withdrawal.
- Photos are gated by rung, block works everywhere, and photo screens run under FLAG_SECURE.

## M4 — Profile (2026-12-02)

- Profile details and the Chapter Card, with a reveal rung chosen for each field.
- Photos: EXIF and GPS stripped, a blurred copy, and moderation by a person with a reason and an appeal.
- The profile line is checked automatically for contact and payment details.

## M3 — Verification (2026-12-02)

- Clear-to-Match:
  - verification consent;
  - the claim (divorced, widowed or legally separated);
  - ID and selfie check behind a provider interface (test mode now), with retry and a check by a person;
  - document upload: JPEG, PNG or PDF up to 10 MB, signature checked, envelope-encrypted, private S3
    storage;
  - submission, review, approve, reject with a reason, request more information (new state
    `info_requested`), appeal, revoke.
- Admin console: a reviewer queue and a case page. Documents can be opened only by the reviewer who claimed
  the case, are never cached, and every view and decision is audited with the IP.
- Documents are deleted after review: at once on approval, after the appeal window on rejection (since 2026-12-05: at once on rejection too). Every
  deletion is checked against storage (404) and recorded. An hourly sweep also removes stray objects.
  Account deletion erases files.
- The badge shows in `/v1/me` and in the app. Changing identity data after approval revokes the badge.
- The app's verification screens run under Android's FLAG_SECURE.

## M2 — Auth (2026-12-02)

- Phone OTP sign-in, WhatsApp first with SMS fallback (behind `IOtpSender`):
  - the code is hashed, expires in 5 minutes and allows 5 attempts before a lock;
  - limits per phone, device and IP, a resend cooldown, +91 numbers only, and a daily cap against SMS
    pumping;
  - app attestation is required.
- JWT access tokens and rotating refresh tokens with reuse detection, plus logout.
- Members:
  - consent with the exact text stored;
  - name, gender and date of birth set only by the member, with edits audited by field name;
  - 18+ gate: an under-18 sign-up is deleted, and only the fact that it was blocked is recorded;
  - language switch.
- Account deletion: immediate sign-out, then a job deletes everything within 24 hours.
- App: the whole sign-in and onboarding flow in Telugu and English, opt-in biometric unlock, sign-out and
  delete. This replaces the M0 hello screen.
- Staging: an admin-only "Test codes" page while the fake sender is used.

## M1 — Promo site and concierge tools (2026-12-02)

- The promo site has every section, in Telugu and English: hero, problem, how verification works,
  the trust charter, the privacy promise, FAQ, the app badge and the footer, plus a draft privacy page.
- Waitlist form with Cloudflare Turnstile (lazy-loaded), and a WhatsApp share card and link.
  Analytics are cookieless (Cloudflare Web Analytics, only when configured).
- `POST /v1/waitlist`:
  - captcha, a per-IP rate limit and CORS;
  - +91 numbers only;
  - duplicates are ignored without revealing them;
  - the exact consent text is stored.
- Admin: a waitlist list and CSV export for support and admin roles. Every call is audited with the
  staff IP.
- Staff IPs live in `audit_log_ip`, a separate table that can be masked. A daily Hangfire job masks them
  after the retention period.
- The staging admin console is reachable only over Tailscale.

## M0 — Foundations (2026-12-01)

- Monorepo layout: `apps/{api,admin,web,mobile}`, `packages/contracts`, `infra`, `docs`.
- API (.NET 10 LTS):
  - Clean Architecture projects;
  - `/health/live`, `/health/ready` (Postgres, Valkey) and `GET /v1/status`;
  - OpenAPI at `/openapi/v1.json`, kept in sync with `packages/contracts/openapi/v1.json` by a test;
  - admin endpoints only on internal port 8081, with a shared key.
- Database: EF Core with Npgsql; first migration `InitialFoundations` creates the staff Identity schema and
  the append-only `audit_log`, which a trigger enforces.
- Observability: Serilog JSON logs; Sentry with PII off and in-app scrubbing of phone numbers, tokens,
  emails and request bodies.
- Admin console (Blazor Server, its own container):
  - staff sign-in with email and password plus a mandatory authenticator app;
  - no self-registration, and the first admin is seeded from secrets;
  - lockout after 5 failures, 20-minute sessions;
  - every sign-in outcome audited.
- Promo site (Astro + Tailwind): one static page with a Telugu/English toggle, a strict CSP and Cloudflare
  Pages headers.
- Mobile (Flutter, Android 8+):
  - English and Telugu localisation, ready for Hindi;
  - large-text, high-contrast theme;
  - a hello screen that calls `/v1/status`;
  - widget tests, including 200% text and accessibility guidelines.
- Infra:
  - local docker-compose (Postgres 17, Valkey 8, migrate, api, admin);
  - Coolify staging stack;
  - `.env` examples for local, staging and production;
  - smoke test.
- CI (GitHub Actions): tests for every app; on `main`, push images to GHCR, then the Coolify webhook, then
  a smoke test of the deployed version.
