# M7 — Payments: status report

Spec: [M7.md](M7.md). Covers FR-80 and FR-81. Checkpoint: test-mode payments succeed, fail and refund
correctly; a replayed webhook does not double-charge; no feature is paid that does not work.

**Important limit:** no Razorpay account or keys exist yet. "Test mode" here means the `fake` gateway. It
uses the same signature code (HMAC-SHA256 over Razorpay's documented formats) and the same endpoints and
database. The same checks must be run once more against Razorpay's own test mode when keys arrive (demo
step 8).

## Checkpoint evidence (API tests against Postgres and Valkey)

| Check | Test |
| --- | --- |
| A payment succeeds | `A_test_mode_payment_succeeds_and_the_paid_feature_works`: a forged signature is refused (`payment_unverified`) and gives nothing. A valid one starts Plus. |
| A payment fails | `A_failed_payment_gives_nothing_and_a_bad_webhook_signature_is_ignored`: a `payment.failed` webhook marks the payment failed, and no plan starts. A webhook with a bad signature gets 400. |
| Refunds are correct | `Refunds_full_partial_and_a_gateway_refusal_records_nothing`:<br>• a gateway refusal returns 502 and records nothing;<br>• a partial refund, then an over-refund, which is refused;<br>• a full refund ends the plan at once;<br>• the gateway received exactly ₹50 + ₹99;<br>• audited with the staff IP;<br>• the support role gets 403. |
| A replayed webhook does not double-charge | `A_replayed_webhook_does_not_double_charge_or_double_extend`: the same event twice, then the same payment under a new event id, then the app's own confirmation. Result: one paid payment, and one 7-day plan. |
| No feature is paid that does not work | Same success test: the free tier gets 10 suggestions a day; after payment the same member gets all 14 candidates (Plus limit 25). `With_flags_off_nothing_is_sold`: when the flags are off, the plan screen lists no unlocks and checkout returns `plans_unavailable`. The plan screen lists only unlocks whose flag is on. |

## Also tested

- The plan screen shows the price, the unlocks and the live matching count before payment (3 of 3 seeded
  profiles). Chat with matches is in the "always free" list.
- Checkout with the same `Idempotency-Key` returns the same payment; a missing key is refused.
- The monthly plan renews by `subscription.charged` (to 60 days). One-tap cancel stops renewal: the
  gateway is told to cancel at the end of the cycle, and access stays until `EndsAt`.
- Reply-guarantee report: a paying member with 1 contact and 0 replies over 14 days is listed. Support
  extends the plan by 7 days, and the action is audited.
- Unit: a payment activates once; refunds are bounded; cancel keeps the paid days; renewal extends from the
  current end; extensions are 1 to 60 days; signature formats; a webhook replay has a stable id even
  without the event-id header.
- Admin console: an admin refunds in rupees; support sees no refund button but can extend; reviewers
  can't open Billing.
- App: price, unlocks, live count and the free list; paying sends the gateway result to the server; one tap
  stops renewal; cancelled and failed payments say no money was taken; plans off shows nothing for sale;
  Telugu at 200% text.

## Built

- **Domain:** `Payment` (created, paid, failed, refunded, partially refunded), `Subscription` (active,
  cancelled, expired, refunded) and `ProcessedWebhook`. Migration `Billing` adds `payments`,
  `subscriptions` and `processed_webhooks`.
- **Gateway:** `IPaymentGateway`, with `RazorpayGateway` (orders, subscriptions, cancel, refund) and a
  `fake` gateway, which is refused in Production.
- **Member API:**
  - `GET /v1/billing/plans`;
  - `POST /v1/billing/checkout` (requires `Idempotency-Key`);
  - `POST /v1/billing/confirm`;
  - `POST /v1/billing/cancel`.
- **Webhook:** `POST /v1/billing/webhook`. The signature is checked over the raw body, and replays are
  ignored. It handles `payment.captured`, `order.paid`, `subscription.charged`, `payment.failed`,
  `subscription.cancelled` and `subscription.halted`.
- **Admin API and console (Billing page):** payments list (paginated, filter by member), refunds (admin
  only), extensions (support and admin), and the reply-guarantee report.
- **Feature flags:** `Features:PaidPlans` (master switch, **off** by default in staging and production),
  `ExtraSuggestions` and `ReplyGuarantee`. Plus raises daily suggestions from 10 to 25.
- **Hourly job** `subscription-expiry`.
- **App:** a plan screen under **Me** → **Plans and payment**. Razorpay Standard Checkout
  (`razorpay_flutter`, MIT; it pulls in Razorpay's Android checkout SDK) is behind `PaymentLauncher`. No
  phone or name is passed to the checkout.

## Tests

API: 166 unit and 113 API tests. Admin: 33. Mobile: 47 widget tests. All pass.

## Demo script

1. Rebuild the local stack (`docker compose -f infra/docker-compose.yml up -d --build`). Development uses
   the fake gateway, and plans are on locally. Staging and production keep them off until
   `FEATURE_PAID_PLANS=true`.
2. Sign in as a verified member (see the M5 demo). Under **Me**, open **Plans and payment**. Check the live
   count, the prices (placeholders), the unlocks and the "Always free" list.
3. In the emulator, the fake gateway can't open a real sheet. Use the API instead:
   `POST /v1/billing/checkout` with `Idempotency-Key: demo-1`, then `POST /v1/billing/confirm` with the
   signature `HMAC_SHA256("local-dev-razorpay-test-secret", "<orderId>|pay_demo")`.
4. Reopen the plan screen: it shows "Your plan". **Today** now allows up to 25 suggestions (from tomorrow,
   or after changing filters).
5. Send the same webhook twice (see the test for the body). The payment count stays at 1.
6. In the console, open **Billing**: the payment is listed. As an admin, refund ₹50, then the rest. The
   plan ends, and both refunds are in the audit log.
7. For the monthly plan, tap **Stop renewal**. It shows "You keep Plus until …".
8. **When Razorpay test keys exist:** set `BILLING_GATEWAY=razorpay` and the keys on staging. Add a
   dashboard webhook to `https://<api>/v1/billing/webhook` with the secret. Repeat steps 2–7 with test
   UPI (`success@razorpay`, `failure@razorpay`) and test cards.

## Not done

- **Real Razorpay test-mode run.** There is no account or keys yet (open question).
- **Real prices.** ₹499 a month and ₹149 a week are placeholders, in configuration only, and plans are
  off by default.
- **Invoices or GST receipts.** Not in the spec; this needs a decision on how GST is shown.
- **Automatic reply-guarantee remedy.** The spec says manual in the pilot. The report and the extend and
  refund tools are built.
- **The app does not poll after payment.** If the app closes before confirming, the webhook still
  activates the plan, and it shows on the next open.

## TODOs left

- `TODO(owner)`: prices, Razorpay keys, the monthly plan id, and the product name shown on the checkout
  sheet.
- `TODO(counsel)`: how long to keep payment records after account deletion. Today they are deleted with
  the member.
