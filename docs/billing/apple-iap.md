# Apple in-app purchase (iOS)

**Owner decision 2026-12-06:** on iOS, Plus is sold through Apple's in-app purchase. Android keeps Razorpay. Built in
slice iOS-2 (API) and iOS-3 (app; `docs/ios.md`, "In the app"). Plan rules for members: `plan-terms.md`, "On
iPhone".

## How a purchase flows

1. The plan screen (`GET /v1/billing/plans`) gives each plan's `appleProductId` while `AppleStore:Enabled` is on.
2. The app buys that product with StoreKit 2 and sets `appAccountToken` to the member's ID.
3. The app sends the signed transaction to `POST /v1/billing/apple/verify` with the terms version it showed. The
   server checks it and returns the plan screen with `current.store = "app_store"`.
4. Apple sends server notifications to `POST /v1/billing/apple/notifications` for renewals, renewal on or off,
   expiry, refunds and revocations.

**Restore purchases** sends each current transaction to the same verify endpoint. It is safe to repeat: each Apple
transaction ID is recorded once.

The app finishes a transaction with Apple only after verify answers 200 (or 409 `purchase_other_account`). Anything
else leaves it unfinished, and StoreKit hands it to the app again at the next launch. Renewals and Ask to Buy approvals
reach the app the same way and are sent to verify without a `termsVersion`; the server then records the current one.

## What the server checks

Every signed item (transaction or notification) is a JWS signed with ES256, with the certificate chain in `x5c`.
- The chain ends in **Apple Root CA - G3**, bundled as `AppleRootCA-G3.cer`. Its SHA-256 fingerprint is pinned in
  code: `63343ABF…653E9179`, as published at apple.com/certificateauthority. The root the sender includes is never
  trusted.
- The leaf certificate carries Apple's marker `1.2.840.113635.100.6.11.1` and the intermediate
  `1.2.840.113635.100.6.2.1`.
- The signature matches the leaf's key, and the chain is valid at the time Apple signed. There is no online
  revocation check, as in Apple's own libraries when offline.
- The bundle ID is `AppleStore:BundleId`, and the product is one of `AppleStore:Products`.
- In `/verify`, `appAccountToken` must be the signed-in member. A purchase made for another account is refused with
  `purchase_other_account` and never moved: one person, one account.
- Environment:
  - `Production` is real money: the amount is Apple's price in INR, in paise.
  - `Sandbox` is TestFlight and App Review. It is accepted while `AppleStore:AcceptSandbox` is on (default), and the
    amount is recorded as 0.
  - `Xcode` is StoreKit testing on a Mac. It is accepted only outside Production.

Apple publishes no .NET library, so this is .NET's own cryptography. Tests sign with a test chain that has the same
markers (`AppleTestSigner`). `AppleStore:ExtraRootCertificates` lets a test or a developer trust that chain, or
Xcode's StoreKit test certificate; the API refuses to start in Production with it set.

## Notifications handled

| Apple `notificationType` | What happens |
| --- | --- |
| `SUBSCRIBED`, `DID_RENEW`, `OFFER_REDEEMED`, `ONE_TIME_CHARGE` | Recorded like a verify; a renewal moves the end to Apple's date. Days staff added stay on top |
| `DID_CHANGE_RENEWAL_STATUS` | `AUTO_RENEW_DISABLED`: the plan stops renewing, and paid days stay. `AUTO_RENEW_ENABLED`: renewing again |
| `EXPIRED`, `GRACE_PERIOD_EXPIRED` | Renewal stops; the plan ends at its end date |
| `REFUND`, `REVOKE` | The payment is marked refunded, the period ends now, and it is audited |
| `DID_FAIL_TO_RENEW` | Counted as a payment failure, which feeds the alert |
| anything else | Acknowledged |

Each notification is handled once (`processed_webhooks`, key `apple:<notificationUUID>`). A bad signature gets 400,
and Apple retries. Notifications for another bundle get 200 and are ignored.

## What the server never does for Apple

- **Cancel.** `/v1/billing/cancel` only stops Razorpay plans. On iOS the app opens Apple's subscription settings.
- **Refund.** The admin refund endpoint answers `refund_by_apple`, and the admin console shows no refund button for
  App Store payments.
- **Stop renewal on deletion.** The deletion job skips App Store plans. Sending Apple's ID to Razorpay would fail,
  and the job would retry every hour without finishing. A renewal after deletion is recorded detached
  (`billing.paid_after_deletion`).

## Data

`payments.store` and `subscriptions.store` hold `Razorpay` or `AppStore`; `payments.store_environment` holds
`Production`, `Sandbox` or `Xcode`. For the App Store:
- `gateway_payment_id` is Apple's transaction ID;
- `gateway_subscription_id` is the original transaction ID, the same across renewals (indexed on subscriptions);
- `idempotency_key` is `apple:<transactionId>`.

The migration is `AppleInAppPurchase` (additive; existing rows become `Razorpay`).

## Configuration

| Setting (env) | Default | Notes |
| --- | --- | --- |
| `AppleStore__Enabled` (`APPLE_IAP_ENABLED`) | false | While off, plans carry no `appleProductId`, and both endpoints refuse |
| `AppleStore__BundleId` (`APPLE_BUNDLE_ID`) | `com.secondchapter.app` | |
| `AppleStore__AcceptSandbox` (`APPLE_ACCEPT_SANDBOX`) | true | Needed for TestFlight and App Review |
| `AppleStore__Products__plus_month` / `__plus_week` | empty | TODO(owner): App Store Connect product IDs. Startup fails if enabled with none |

In App Store Connect, under the app's App Information, set **App Store Server Notifications**, Version 2, to
`https://<api host>/v1/billing/apple/notifications` for production and for the sandbox. It needs no secret: the
signature is the proof.

## Not done (owner items in `docs/open-questions.md`)

- Product IDs and prices.
- Extending a renewal date at Apple through the App Store Server API, which needs an API key. Staff extend on our
  side instead.
- Online revocation checks of Apple's certificates.
- Looking up a transaction through the App Store Server API when a notification is missed. Restore purchases in the
  app covers this for the pilot.
