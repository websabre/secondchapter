# iOS app

**Decision (owner, 2026-12-06):** iOS is in the MVP. iPhone only, through a TestFlight pilot, with Apple in-app
purchase for Plus. It is the same Flutter app as Android (`apps/mobile`); only the platform layers differ.

## Slices

| Slice | What | Status |
| --- | --- | --- |
| iOS-1 | iOS project, permissions, protected photo screens, runs on the simulator | Done |
| iOS-2 | API: Apple in-app purchase (verify the signed transaction; Apple's server notifications). See `billing/apple-iap.md` | Done |
| iOS-3 | App: Apple in-app purchase on the plan screen, restore purchases, manage subscription, delete-screen warning | Done |
| iOS-4 | Release: TestFlight workflow (automatic signing), privacy manifest and label, listing draft, icon and launch screen, App Store link on the update screen, legal links on the plan screen | Done in code; the Apple account steps are the owner's (`ios-release.md`) |

Since iOS-3, the iPhone app never offers Razorpay: Plus is bought only through Apple, as Apple requires for a digital
subscription.

## Platform choices (iOS-1)

| Topic | Android | iOS |
| --- | --- | --- |
| App ID | `com.secondchapter.app` | Bundle ID `com.secondchapter.app` |
| Devices | Phones | iPhone only (`TARGETED_DEVICE_FAMILY = 1`). iPad would need its own layouts and screenshots |
| Minimum OS | Flutter default | iOS 15.0 (Flutter default) |
| Plugins | Gradle | Swift Package Manager (Flutter's default here; no Podfile) |
| Code autofill | SMS autofill | iOS offers the code from Messages on its own (`AutofillHints.oneTimeCode`, already set). A WhatsApp code is typed on both |
| Unlock | Fingerprint or screen lock | Face ID or Touch ID (`local_auth`); `NSFaceIDUsageDescription` set |
| Photo screens | `FLAG_SECURE`: no screenshots or recording; hidden in recents | Hidden in the app switcher; covered while the screen is recorded, mirrored or AirPlayed. **iOS cannot block a screenshot** (open question) |
| Languages | Telugu and English | The same, plus Telugu permission texts (`te.lproj/InfoPlist.strings`, needs native review) |
| Local API | `http://10.0.2.2:8080` | `http://localhost:8080`; `NSAllowsLocalNetworking` permits plain HTTP to local addresses only |
| Encryption export | — | `ITSAppUsesNonExemptEncryption = NO`: the app only uses HTTPS and the system's own encryption |
| Push | Not built (FCM open) | Not built (APNs follows the same decision) |

The photo-screen protection lives in `ios/Runner/AppDelegate.swift` (`SecureScreenGuard`). It answers the same
`second_chapter/secure` channel as Android, so `SecureScreen` in Dart did not change. The cover is the app's page
colour with a blur and no text.

## Permission texts (Info.plist)

| Key | English |
| --- | --- |
| `NSPhotoLibraryUsageDescription` | Choose a photo for your profile, or a picture of your document for verification. |
| `NSCameraUsageDescription` | Take a selfie, a profile photo, or a picture of your document for verification. |
| `NSFaceIDUsageDescription` | Unlock Second Chapter with Face ID instead of a new code. |

## Run on the simulator

```sh
cd apps/mobile
xcrun simctl boot "iPhone 17 Pro"            # any iPhone simulator
flutter run -d "iPhone 17 Pro" \
  --dart-define=API_BASE_URL=http://localhost:8080 --dart-define=APP_ENV=local --dart-define=ATTESTATION_TOKEN=fake-ok
```

End to end against the local API (fake OTP sender):

```sh
flutter test integration_test/sign_in_e2e_test.dart -d "iPhone 17 Pro" \
  --dart-define=API_BASE_URL=http://localhost:8080 --dart-define=ATTESTATION_TOKEN=fake-ok
```

A debug build installed by hand quits at launch: Flutter debug builds need `flutter run` attached.

## Apple in-app purchase (API built in iOS-2; app in iOS-3)

- The app buys with StoreKit 2 through `in_app_purchase_storekit` (Flutter team, BSD-3), the iOS part of the
  `in_app_purchase` plugin. The full plugin was not used: it also brings Google Play Billing, which would add the
  billing permission to the Android app, where Razorpay is used. Each purchase carries `appAccountToken` = the
  member's ID, so a purchase cannot be moved to another account.
- The API verifies the signed transaction (JWS) against Apple's root certificate itself, with .NET's own
  cryptography: Apple publishes no .NET library. `POST /v1/billing/apple/verify`.
- Apple's server notifications (version 2) keep the plan in step: renewal, expiry, refund, revoke.
  `POST /v1/billing/apple/notifications`, each event processed once, like the Razorpay webhook.
- The plan screen on iOS shows Apple's local price, what Plus unlocks and how many live matching profiles exist,
  **Restore purchases**, and a one-tap **Stop renewal** that opens Apple's subscription page (Apple owns
  cancellation).
- Chat with a mutual match stays free on both platforms.

### In the app (iOS-3)

| Topic | What the iPhone app does |
| --- | --- |
| Which plans | Only plans with an `appleProductId` that Apple also knows (it returns a price). None: "Plans aren't on sale yet", and Restore purchases stays |
| Price | Apple's price string for the member's storefront (for example "₹399.00"), never our own `pricePaise` |
| Paying | Apple's sheet. The app sends the signed transaction to `/v1/billing/apple/verify`, and calls Apple's `finish` only after the server accepts it. If the server can't be reached, the transaction stays unfinished, and Apple offers it again at the next launch |
| Another account | `purchase_other_account`: the member is told this Apple ID pays for another account. The transaction is finished, so it does not block, and is not moved |
| Ask to Buy | "Waiting for approval". The approval arrives later and is delivered quietly, like a renewal |
| Renewals and interrupted purchases | A listener, started when the member reaches Home, sends each one to the server |
| Restore purchases | Sends the Apple ID's current subscriptions (asks Apple to sync if there are none) |
| Stop renewal | Opens Apple's subscription settings, then reloads the plan. On Android, a plan bought on iPhone says where to stop it, with no button |
| Terms | The iPhone rows of `plan-terms.md` (Apple's renewal, Apple refunds, delete does not stop Apple). Terms version 2 |
| Delete account | If an Apple plan renews, the screen and the confirm dialog warn first, with a button to Apple's settings (iPhone). On iPhone, if the plan can't be checked, the warning shows anyway |

Code: `lib/services/apple_purchases.dart` (`AppStoreBilling`, `StoreKitBilling`), `AppState.buyFromApple`,
`restoreApplePurchases`, `manageAppleSubscription`; tests in `test/apple_purchase_test.dart` (fake App Store).

**Trying a purchase.** The simulator only buys with an Xcode StoreKit configuration file, and those purchases are
signed with Xcode's own certificate, which the server refuses unless it is added to `AppleStore:ExtraRootCertificates`
(development only; never in production). The realistic test is a TestFlight build with a sandbox Apple ID, after
iOS-4. Without App Store products the iPhone plan screen shows "Plans aren't on sale yet" and Restore purchases.

### Demo (iOS-3, about 5 minutes)

1. `cd apps/mobile && TZ=Asia/Kolkata flutter test test/apple_purchase_test.dart`: 16 tests pass. Each name is a rule.
2. Read `"buying sends Apple's signed purchase for this member, and finishes it only after the server accepts"`:
   the purchase carries `m-1`, and `finish` comes after `/apple/verify` answers 200.
3. Read `"a purchase the server refuses stays unfinished with Apple"`: nothing is finished, and the member is told what
   to do.
4. Run the app on the simulator (command above), go to Me, then Plans and payment: with Apple off in the local API it
   shows "Plans aren't on sale yet" and Restore purchases, and no Razorpay.
5. Read the iPhone terms in `test/apple_purchase_test.dart`'s first test against `plan-terms.md`, "On iPhone".

## Release (iOS-4)

Steps from the Apple account to TestFlight: `docs/ios-release.md`. Store texts: `docs/store/app-store-listing.md`
and `docs/store/app-privacy.md`.

| Topic | What is in the code |
| --- | --- |
| Build and upload | `release` workflow, target `ios`: Flutter tests, `flutter build ios --config-only`, `xcodebuild archive` with automatic signing through an App Store Connect API key, the test-mode copy check, then upload to App Store Connect |
| Settings at build time | `APP_ENV`, `API_BASE_URL`, `ATTESTATION_TOKEN` (staging only), `APP_STORE_ID`, `SITE_URL`, optional `TERMS_URL` |
| Privacy manifest | `ios/Runner/PrivacyInfo.xcprivacy`: no tracking, the collected data of the privacy label. Plugins ship their own |
| Icon | One 1024 × 1024 icon (Xcode makes the sizes), the Play placeholder for now; no iPad sizes |
| Launch screen | The app's page colour (#FAF7F2) instead of white |
| Update screen | On iPhone it says App Store and opens the listing (`APP_STORE_ID`); without the ID it tells the member how to find the app |
| Plan screen | On iPhone, links to the privacy policy and terms of use (App Review guideline 3.1.2) |
| Release copy check | `tool/check_release_copy.py` also reads an iOS `.xcarchive` or `.ipa` |

## Owner items

See `docs/open-questions.md`, "Raised by the iOS app": Apple Developer membership, the India in-app purchase rules,
product IDs and prices, a sign-in for App Review, the reply-guarantee extension, and screenshot blocking.

## Demo script (iOS-1)

1. Start the local stack (`docs/local-testing.md`); check `curl localhost:8080/v1/status`.
2. Run the app on an iPhone simulator as above: the language screen shows in English and Telugu.
3. Choose Telugu, sign in with any 10-digit number; read the code from `/dev/otp?phone=…`.
4. Finish onboarding: you land on Suggestions with "get your badge first".
5. Open the verification flow and the document step; open the app switcher (Simulator menu Device → App Switcher): the app is a
   plain blurred cover, not the screen.
6. In the simulator, Features → Face ID → Enrolled; sign in again. When the app offers Face ID unlock, iOS asks
   with the text above.
