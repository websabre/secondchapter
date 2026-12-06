# iOS app

**Decision (owner, 2026-12-06):** iOS is in the MVP. iPhone only, through a TestFlight pilot, with Apple in-app
purchase for Plus. It is the same Flutter app as Android (`apps/mobile`); only the platform layers differ.

## Slices

| Slice | What | Status |
| --- | --- | --- |
| iOS-1 | iOS project, permissions, protected photo screens, runs on the simulator | Done |
| iOS-2 | API: Apple in-app purchase (verify the signed transaction; Apple's server notifications). See `billing/apple-iap.md` | Done |
| iOS-3 | App: Apple in-app purchase on the plan screen, restore purchases, manage subscription, delete dialog note | Next |
| iOS-4 | Signing, CI build, App Store Connect listing, privacy label, app icon (same final artwork as Android, still a placeholder), TestFlight | Needs the Apple account |

**Before any TestFlight build:** iOS-3 must be in. Until then the iOS plan screen would offer Razorpay, which Apple
does not allow for a digital subscription.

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

- The app buys with StoreKit 2 through the `in_app_purchase` plugin (Flutter team, BSD-3). Each purchase carries
  `appAccountToken` = the member's ID, so a purchase cannot be moved to another account.
- The API verifies the signed transaction (JWS) against Apple's root certificate itself, with .NET's own
  cryptography: Apple publishes no .NET library. `POST /v1/billing/apple/verify`.
- Apple's server notifications (version 2) keep the plan in step: renewal, expiry, refund, revoke.
  `POST /v1/billing/apple/notifications`, each event processed once, like the Razorpay webhook.
- The plan screen on iOS shows Apple's local price, what Plus unlocks and how many live matching profiles exist,
  **Restore purchases**, and a one-tap **Cancel** that opens Apple's subscription page (Apple owns cancellation).
- Chat with a mutual match stays free on both platforms.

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
