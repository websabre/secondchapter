# Plus: prices, renewal, cancellation, refunds and the reply guarantee

**Terms version 2** (2026-12-07). Version 1 was the owner decisions of 2026-12-04; the reply guarantee and refund
policy were proposed by the lead engineer. Version 2 adds the "On iPhone" rules below and changes nothing for
Android.

| Version | Date | Change |
| --- | --- | --- |
| 1 | 2026-12-04 | First terms |
| 2 | 2026-12-07 | "On iPhone": Apple's price, renewal, refunds and deletion (slice iOS-3). Android wording unchanged |
 This is a draft for counsel to review. The wording members see is in the app (`planTerm*` strings in
English and Telugu), filled from the server's values, so the price shown is always the price charged.

**Changing anything below:**
1. Update this file.
2. Update the app strings.
3. Raise `BILLING_TERMS_VERSION`.

Checkout then refuses the old version (`terms_changed`), so the member sees the new terms before paying. Each payment
records the version that was shown (`payments.terms_version`).

## Prices

| Plan | Price (GST included) | Period | Renews |
| --- | --- | --- | --- |
| Plus monthly | ₹399 | 30 days | Yes, automatically, until stopped |
| Plus week | ₹99 | 7 days | Never |

- Every price we show includes GST. There is nothing added at checkout.
- Configuration: `PLUS_MONTH_PRICE_PAISE=39900`, `PLUS_WEEK_PRICE_PAISE=9900`.
- TODO(counsel/CA): the GST invoice. A tax invoice per payment with GSTIN, HSN/SAC and the tax split is not built.
  Decide whether Razorpay's invoices are enough or the app must issue them.

## What Plus unlocks

- 25 daily suggestions instead of 10.
- The reply guarantee.

These stay free for everyone, always: chat with matches, likes, the request tracker and the Reveal Ladder.

Later (not built): AI-assisted analysis and suggestions for better matches. When that ships it becomes a new
unlock behind its own feature flag, and the terms version goes up.

## Pilot: Plus is free for everyone

During the pilot every member gets Plus at no charge, whatever their gender (`FEATURE_FREE_PLUS_FOR_ALL=true`).
- The plan screen says so, shows the prices that will apply after the pilot, and says nothing is charged unless the
  member chooses a plan.
- Checkout is closed (`plus_free_now`).
- The end date, once set (`FEATURE_FREE_PLUS_UNTIL`), is shown on the plan screen as "free for everyone until
  {date}". Without it the screen shows no date. Setting the date does not end the pilot; switching
  `FEATURE_FREE_PLUS_FOR_ALL` off does.
- **Length (owner, 2026-12-06):** 8 weeks from the first real members joining. `FEATURE_FREE_PLUS_UNTIL` is set
  once the launch date is known; it is never set in code.
- **No reply guarantee during free Plus (owner, I-Q1):** no one is paying, so the guarantee is left out of what Plus
  includes, and the screen says it comes with paid plans. A member still on a plan they paid for keeps it.
- **Reminder 7 days before the end (owner, I-Q2), built 2026-12-06:**
  - a daily job, `pilot-ending` (10:00 IST), does nothing until `FEATURE_FREE_PLUS_UNTIL` is set and the pilot is
    on;
  - from 7 days before the end, it writes one in-app notification, `pilot_ending`, to each live member (active,
    and seen in the last 14 days). It sends once only: the notification itself is the marker, so no migration was
    needed. If the end date moves later, the member gets one more reminder for the new date;
  - the text: "Free Plus is ending soon. See the date and the prices after it. Nothing is charged unless you choose
    a plan". It opens the plan screen. **Changed from the design:** a notification carries no values, so the date
    and the prices are on the plan screen it opens, not in the notice itself;
  - in those 7 days the plan screen's banner title counts down: "Free Plus ends in {n} days, on {date}", then
    "tomorrow" and "today";
  - tests: `PilotEndingTests` (nothing before the window, one per live member inside it, none for paused or
    dormant members, none with the pilot off, none without a date or after it), and `plus_test.dart` and
    `billing_test.dart` in the app.

## Renewal (Plus monthly)

1. Renews automatically every 30 days at the current price until the member stops it.
2. **Reminder:** an in-app notice 3 days before each renewal (`renewal-reminder` job), once per renewal. It opens the
   plan screen, which shows the date and the amount. Razorpay's own pre-debit notice for the mandate is separate.
   TODO(owner): confirm in the Razorpay dashboard that it is on.
3. **Stop at any time:** one tap, "Stop renewal". Plus continues until the end of the period already paid for. Nothing
   more is charged.
4. If the price changes, current members keep their price until their next renewal, and the reminder states the new
   price. TODO(owner): Razorpay subscriptions are fixed to a plan, so a price change means a new plan id and a
   re-authorised mandate. Decide whether existing members keep the old price (simplest) or re-authorise.

## Refunds

| Situation | What happens | Who |
| --- | --- | --- |
| Charged twice, charged by mistake, or paid but Plus did not start | Full refund of that payment (or Plus is activated, if they prefer) | Admin |
| A renewal they didn't want, raised within 48 hours of the charge | Full refund of that renewal; Plus ends | Admin |
| Reply guarantee (below) | One more period free, or a full refund of that payment if they prefer | Support (extension) or admin (refund) |
| Anything else, for example stopping halfway through a period | No refund of part of a period. They keep Plus until it ends. | n/a |
| Account deleted | Renewal stops at once (cancelled at Razorpay before any data is deleted). Unused days are not refunded. The delete dialog says this. | Automatic |

- Refunds go back through Razorpay to the original UPI or card. How long the bank takes is up to the bank.
- Every refund is audited with a reason.
- TODO(counsel): Consumer Protection (E-Commerce) Rules and RBI e-mandate rules. Check this table, and the 48-hour
  window, before payments go live.

## On iPhone: bought through Apple (owner decision 2026-12-06)

On iOS, Plus is bought with Apple's in-app purchase (Apple's rules for digital subscriptions). Apple is the seller, so
some rules above work differently. Technical detail: `docs/billing/apple-iap.md`.

| Topic | On iPhone |
| --- | --- |
| Price | Apple's price for the product in India, shown by Apple in the app. TODO(owner): App Store price points may not match ₹399 and ₹99 exactly |
| Renewal | Plus monthly is an Apple monthly subscription: it renews every calendar month on Apple's date, not every 30 days. Plus week is a non-renewing subscription: 7 days from purchase |
| Renewal reminder | Apple sends its own; the in-app reminder still runs on our side |
| Stop renewal | One tap opens Apple's subscription settings, where the member stops it. Plus continues until the end of the period, as on Android |
| Refunds | Only Apple can refund. The member asks Apple (reportaproblem.apple.com); our record updates when Apple refunds. Staff cannot refund an Apple purchase |
| Reply guarantee | Staff add the free period (extension) as on Android. A refund instead means asking Apple |
| Account deleted | The server cannot stop an Apple subscription. The app tells the member to stop it in Apple's settings before deleting. If Apple renews later, the payment is kept detached and Apple handles any refund |

The iOS plan screen shows these rows (`planTerm*Apple` strings), and the delete screen and its dialog warn when an
Apple plan renews (`deleteAppleWarning`). They came in with terms version 2. Without the "or a full refund" wording, the
reply guarantee on iPhone is one more period free; a refund means asking Apple.

## Reply guarantee

**Promise (app text):** *If you contact at least 3 verified, active members in your first 14 days and none of them
replies, you get one more period free, or a full refund if you prefer. Ask support.*

**When it applies:**
- The member paid for the period. Free pilot Plus is not covered.
- In the first 14 days of that paid period, they contacted at least 3 **different** people who were verified and
  active. A contact is a like, a number request, or a first message to a match.
- **None** of them replied within 14 days of being contacted. Accepting, declining or writing back all count as a
  reply. A "no thank you" is a reply.

**Remedy:**
- One more period of the same plan, free: 7 days for Plus week, 30 days for Plus monthly.
- Or, if the member prefers, a full refund of that payment.
- Once per paid period.

**Why these rules:**
- One or two unanswered likes are normal. Three different people all silent for two weeks means the member really
  got nothing for the money.
- Declines count as replies because the promise is about being answered, not about being accepted.
- "Different people" stops one person being contacted three times to qualify.

**How it runs in the pilot (manual):**
1. The admin console, Billing, Reply guarantee, lists qualifying periods with the suggested extension pre-filled.
2. Support extends. If the member asks for a refund, an admin refunds that payment in full.
3. Applied periods drop off the list. The `runbook.md` describes the steps.
4. Automating it is out of scope (spec: "automated reply guarantee" is out).
