# iPhone release: from the Apple account to TestFlight (slice iOS-4)

Everything in the code is ready. The steps below need the owner's Apple account and are done once, in order. After
that, each TestFlight build is one run of the `release` workflow. The listing text is in
`store/app-store-listing.md`, and the privacy answers are in `store/app-privacy.md`.

## 1. Apple Developer Program (owner)

1. Enrol as an **organisation**, not an individual, so the App Store shows the company as the seller. Apple asks for
   a D-U-N-S number for the legal entity. Enrolment has a yearly fee (TODO(owner): check the current price on
   developer.apple.com). The owner holds the Account Holder role.
2. Note the **Team ID** (10 characters, Membership details). It goes into GitHub as `APPLE_TEAM_ID`.

## 2. App ID and the App Store Connect record (owner)

1. Certificates, Identifiers and Profiles: register the App ID `com.secondchapter.app` (explicit). In-App Purchase
   is on by default. Nothing else is needed: no push yet, no Sign in with Apple, no associated domains.
2. App Store Connect, Apps, "+": new iOS app, name and bundle ID from `store/app-store-listing.md`, SKU
   `second-chapter-ios`.
3. Note the app's **Apple ID** (a number, App Information). It goes into GitHub as `APP_STORE_ID`, so the
   "update the app" screen can open the listing.
4. Business (Agreements, Tax and Banking): accept the **Paid Apps** agreement and add the bank account and tax forms.
   In-app purchases do not work without it, even in TestFlight.

## 3. API key for the build (owner)

App Store Connect, Users and Access, Integrations, App Store Connect API: create a **Team key** with the **Admin**
role. Xcode needs Admin to create the distribution certificate and profile in the cloud ("automatic signing"), so
nobody handles certificate files. Download the `.p8` file once and keep an offline copy, then delete it from the
laptop. Note the Key ID and the Issuer ID.

## 4. GitHub (owner, or the lead engineer with the owner's go-ahead)

Settings, Environments, new environment **`ios-release`** (add yourself as a required reviewer):

| Kind | Name | Value |
| --- | --- | --- |
| Secret | `APP_STORE_CONNECT_API_KEY_P8` | The full text of the `.p8` file |
| Secret | `APP_STORE_CONNECT_KEY_ID` | Key ID |
| Secret | `APP_STORE_CONNECT_ISSUER_ID` | Issuer ID |
| Variable | `APPLE_TEAM_ID` | Team ID |
| Variable | `APP_STORE_ID` | The app's Apple ID (number) |
| Variable | `SITE_URL` | The promo site, no trailing slash. The plan screen links its `/privacy` page (App Review requires it) |
| Variable | `STAGING_API_URL`, `PRODUCTION_API_URL` | As for the other environments |

**Cost:** the iOS job runs on a macOS runner. On a private repository GitHub bills macOS minutes at 10 times the
Linux rate, against the plan's included minutes. A build takes roughly 20 to 30 minutes (TODO: measure on the first
run). The job only runs when someone starts it.

## 5. Each TestFlight build

Actions, `release`, Run workflow: target `ios`, a `build_number` higher than the last upload, and `api`:

- **staging** (testers only): uses the staging API and its fake attestation (`fake-ok`), so sign-in codes come
  from the staging fake sender. The build includes the test-mode copy, and the workflow checks that it does.
- **production**: blocked until App Attest is built. Production refuses to send codes without a real app check
  (open questions, "App Attest"). The workflow checks that the build has no test-mode copy.

The job runs the Flutter tests, archives with automatic signing, checks the compiled app, and uploads it to App
Store Connect. The build appears in TestFlight after Apple's processing (usually minutes). It answers the encryption
question itself (`ITSAppUsesNonExemptEncryption = NO`). The obfuscation symbols are kept as a workflow artifact for 30
days.

## 6. TestFlight (owner)

1. **Internal testing:** add team members in Users and Access, then add them to an internal group. No Apple review
   is needed. Good for the 10-person dry run (`ops/pilot-dry-run.md`).
2. **External testing** (pilot members outside the team): needs Beta App Review for the first build, with the
   App Review sign-in (open question) and the review notes in `store/app-store-listing.md`.
3. **Sandbox testers** (Users and Access, Sandbox) to try Plus purchases once `APPLE_IAP_ENABLED` is on. TestFlight
   purchases are always sandbox purchases: nobody is charged, and the server records ₹0.
4. Fill in App Privacy (`store/app-privacy.md`) and the age rating before external testing or review.

## 7. Before turning on Plus for iPhone

1. Create the two products and the subscription group (`store/app-store-listing.md`, "In-app purchases").
2. Set App Store Server Notifications (version 2) to `https://<api>/v1/billing/apple/notifications` for production
   and sandbox (`billing/apple-iap.md`).
3. Set `APPLE_IAP_ENABLED=true` and `APPLE_PRODUCT_PLUS_MONTH` / `_WEEK` on staging; test with a sandbox tester in a
   staging TestFlight build: buy, restore, stop renewal in Apple's settings, refund through Apple's sandbox.

## Checked locally without the Apple account (2026-12-08)

`flutter build ios --release --config-only` with production settings, then `xcodebuild archive` with signing off:
the archive builds; it contains the icon set, the privacy manifest and version 1.0.0 (1); and
`tool/check_release_copy.py` passes on it (no test-mode copy) and fails when told to expect it. Not checked until the
first real run: signing, the upload, and the runner's Xcode version.
