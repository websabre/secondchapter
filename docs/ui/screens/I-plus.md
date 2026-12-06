# I · Plus

**Covers:**
- the plan screen: the price including GST, what Plus adds, and how many live profiles match, all before paying;
- the auto-renew disclosure next to the price, and every clause before paying;
- the reply guarantee in simple words;
- paying through the payment component (Razorpay Checkout today; decision 2);
- a running plan: when it renews and for how much, with **Stop renewal** as one tap;
- the free-Plus pilot banner with its end date (`pilotEndsAt`, API commit 1816248; decision 3);
- loading, error, not on sale, and not yet verified.

All screens use the design system (`lib/ui/`). Telugu copy needs native review (`apps/mobile/lib/l10n/glossary.md`).

## Flow

```text
Me ─ Plans and payment ─┬─ pilot on ──────── banner "free for everyone until {date}" · what you have · always free
                        ├─ not on sale ───── banner · always free
                        ├─ no plan ───────── count · what Plus adds · choose a plan ─ Pay ─ Razorpay sheet ─ result
                        │                    reply promise · before you pay · always free
                        └─ plan running ──── your plan · renews on {date} for {price} · Stop renewal (one tap)
                                             reply promise · Help with a payment · always free
```

## Behaviour and API changes in this slice

**API:** `pilotEndsAt` on `GET /v1/billing/plans`, committed separately (1816248). It is null until the owner sets
`FEATURE_FREE_PLUS_UNTIL`, and then the banner shows no date. No new dependency.

| # | Change | Why |
| --- | --- | --- |
| I-1 | **Choose, then pay.** Each plan is a `PlanCard` showing its price, with GST included and the renewal in words. Nothing is chosen at first, and the pinned **Pay** button appears once you choose. Before: a pay button inside each card. | One task per screen; no plan is pushed |
| I-2 | **What Plus adds** is listed once, above the plans. Before, it was repeated in each card. Only unlocks the server lists are shown, as before. | Fewer words |
| I-3 | **The live count** is a banner at the top. When it is 0 the banner is a warning, as before ("Change your filters before you pay"). | Rule: count before payment |
| I-4 | **Not yet verified:** the banner says no one is shown until you have the badge, so Plus adds nothing yet. Before, it said "No profiles match your filters", which was misleading: the server returns 0 for anyone unverified. Paying is still possible, as before. | Honest paywall |
| I-5 | **Our reply promise**, in three short lines with the server's numbers, sits above the clauses. The full clause stays under **Before you pay**. | Brief: guarantee in simple words |
| I-6 | **Plan running:** a card with the plan, "Renews on {date} for {price}" or "Active until {date}", and **Stop renewal** with "One tap. You keep Plus until {date}, and nothing more is charged." Still one tap, with no dialog. | Rule: cancellation is one tap |
| I-7 | **Help with a payment** opens Support, for refunds and payment problems. | Rule "support that answers" |
| I-8 | **Pilot:** a success banner, "Plus is free for everyone until {date}" (or "during the pilot" when there is no date), the existing line on later prices, then **What you have now**. | Brief; decision 3 |
| I-9 | **Payment results** are banners: received (success), not completed (info), failed or terms changed (error). | Design system |
| I-10 | **Loading and error:** a skeleton, then on failure an error with **Try again**. Before, a failed load kept the spinner forever. | Design system; bug |
| I-11 | **The result is always seen.** After paying, a cancelled payment or stopping renewal, the page scrolls back to the top, where the banner is. Pay and Stop renewal sit lower down, so the banner was off screen (found in the goldens). With reduced motion it jumps instead of scrolling. | One task per screen |
| I-12 | **Free Plus shows no reply guarantee** (owner decision I-Q1). Under What you have now: "25 suggestions a day", then the note "The reply guarantee comes with paid plans." The API leaves the guarantee out of the unlocks while free Plus is on (commit 8c58043). | Owner decision |

**Not built, by decision 2:** the Play billing sheet and "cancel via Play". Paying opens the Razorpay sheet through
`PaymentLauncher`, which is the swappable payment component. Play Billing is its own milestone.

## Screens

### I1 Plus: choose a plan

- heading "Plus", the line "What Plus adds, what it costs, and how many people it can show you, before you pay.";
- count banner (`plan-live-count`): "12 verified, active profiles match your filters right now.";
- **What Plus adds:** check lines from the server's unlocks ("25 suggestions a day", "Reply guarantee: …");
- **Choose a plan:** `PlanCard`s (`plan-plus_month`, `plan-plus_week`):
  - Plus · monthly: "₹399" and "a month, GST included. Renews every month until you stop it.";
  - Plus · one week: "₹99" and "for 7 days, GST included. Does not renew.";
- **Our reply promise:** "Contact at least 3 verified, active members in your first 14 days." · "If none of them
  replies, you get one more period free, or your money back." · "Ask support. A person checks it and sorts it out.";
- **Before you pay** (`plan-terms`): the eight existing clauses, filled in from the server's values;
- **Always free:** check lines;
- pinned, once a plan is chosen: **Pay ₹399 · renews monthly** or **Pay ₹99** (`plan-buy-<code>`). It opens the
  payment sheet.

### I2 Plus: plan running

- the result banner after paying (`plan-message`), "Payment received. Plus is on.";
- card (`plan-current`): "Your plan: Plus · monthly", "Renews on Jan 2, 2027 for ₹399", **Stop renewal**
  (`plan-cancel`), and the line "One tap. You keep Plus until Jan 2, 2027, and nothing more is charged.";
- after stopping: the banner "Renewal stopped. You keep Plus until {date}.", and the card reads "Active until {date}";
- the count, **Our reply promise**, **Help with a payment** (`plan-help`) and **Always free**.

### I3 Plus: pilot

- success banner (`plan-free`): "Plus is free for everyone until 31 Mar 2027", with the existing line "You already have
  everything below. After the pilot, Plus will cost ₹399 a month or ₹99 a week, GST included. …";
- the count, **What you have now** ("25 suggestions a day", then "The reply guarantee comes with paid plans.",
  `plan-guarantee-paid`), and **Always free**. No plans, no Pay, no clauses, and no reply promise.
- **Planned, not built:** in the last 7 days the banner adds "Free Plus ends in {n} days", alongside an in-app
  reminder (owner decision I-Q2; design in `docs/billing/plan-terms.md`).

### I4 Plus: not on sale

- info banner (`plan-unavailable`): "Plans aren't on sale yet. Everything below stays free."; the count; **Always
  free**.

### States

- loading: `LoadingSkeleton`; error: `ErrorState` with **Try again** (`retry`);
- not yet verified (`plan-unverified`): a warning banner in place of the count, "Get your Clear-to-Match badge
  first" with "Until then no one is shown to you, so Plus adds nothing yet."

| Text | English | Telugu |
| --- | --- | --- |
| Heading | Plus | ప్లస్ |
| Line | What Plus adds, what it costs, and how many people it can show you, before you pay. | ప్లస్‌తో ఏం వస్తుంది, ఎంత ఖర్చవుతుంది, మీకు ఎంతమందిని చూపగలదు: చెల్లించే ముందే. |
| Section | What Plus adds | ప్లస్‌తో అదనంగా వచ్చేవి |
| Section | Choose a plan | ప్లాన్ ఎంచుకోండి |
| Monthly note | a month, GST included. Renews every month until you stop it. | నెలకు, జీఎస్టీతో కలిపి. మీరు ఆపే వరకు ప్రతి నెలా పునరుద్ధరించబడుతుంది. |
| Week note | for {days} days, GST included. Does not renew. | {days} రోజులకు, జీఎస్టీతో కలిపి. పునరుద్ధరించబడదు. |
| Section | Our reply promise | మా జవాబు హామీ |
| Promise 1 | Contact at least {count} verified, active members in your first {days} days. | మొదటి {days} రోజుల్లో కనీసం {count} మంది ధృవీకరించబడిన, యాక్టివ్ సభ్యులను సంప్రదించండి. |
| Promise 2 | If none of them replies, you get one more period free, or your money back. | వారిలో ఎవరూ జవాబు ఇవ్వకపోతే, మరో కాలం ఉచితం, లేదా మీ డబ్బు తిరిగి. |
| Promise 3 | Ask support. A person checks it and sorts it out. | సహాయ బృందాన్ని అడగండి. ఒక వ్యక్తి చూసి పరిష్కరిస్తారు. |
| Stop help | One tap. You keep Plus until {date}, and nothing more is charged. | ఒక్క ట్యాప్. {date} వరకు ప్లస్ మీకు ఉంటుంది, ఇంకేమీ తీసుకోము. |
| Help | Help with a payment | చెల్లింపు విషయంలో సహాయం |
| Pilot, dated | Plus is free for everyone until {date} | {date} వరకు ప్లస్ అందరికీ ఉచితం |
| Section | What you have now | ఇప్పుడు మీకు ఉన్నవి |
| Unverified | Until then no one is shown to you, so Plus adds nothing yet. | అప్పటివరకు మీకు ఎవరూ కనిపించరు, కాబట్టి ప్లస్ వల్ల ఇంకా ఏమీ రాదు. |

## Shared pieces (design system)

- **`PlanCard`** (existing): used as designed, one choice of several. Its feature list is left empty, because the
  unlocks are listed once above.
- No new component.

## Accessibility

- Plan cards read "Plus · monthly, ₹399, a month, GST included. Renews every month until you stop it, not checked,
  button", and are announced as a group of choices.
- The Pay button names the amount and the renewal. The result banner is announced when it appears.
- Stop renewal has the line under it, so the consequence is read before tapping.
- No price is shown only as a number: each has its period and "GST included" in words.

## Tests

- **Existing:** `billing_test.dart`, updated where the flow gained a step: choose the plan, then pay. The price,
  clause, pilot, terms-changed and reminder tests keep their checks.
- **`test/plus_test.dart`** (new):
  - nothing is chosen at first and there's no Pay button;
  - choosing shows the right Pay button;
  - the reply promise uses the server's numbers;
  - stopping renewal is one tap, with no dialog;
  - the pilot banner with a date and without one;
  - an unverified member sees the badge banner;
  - a failed load offers Try again;
  - Help with a payment opens Support;
  - after paying, the page scrolls back so the result is seen.
- **`test/ui/screens/i_plus_golden_test.dart`** and **`i_plus_a11y_test.dart`:** every screen and state, in English
  and Telugu, at 100% and 200% text.

## Screenshots

- `I/screens-en-100.jpg` and `I/screens-te-200.jpg`: the 16 goldens in order:
  - I1: the top, the plans, a chosen plan, the promise, the clauses, a count of 0, not verified, load error, payment
    not completed;
  - I2: paid, running, running further down, stopped;
  - I3: the pilot with a date and without one;
  - I4: not on sale.

**Checked on the emulator against the local API**, as Lakshmi (`9000000001`), by reading the accessibility tree:
- "380 verified, active profiles match your filters right now.", What Plus adds, and both plans with their price
  and renewal in words. There was no Pay button;
- choosing Plus · monthly showed "Pay ₹399 · renews monthly". Choosing Plus · one week changed it to "Pay ₹99", and
  the cards reported checked and not checked;
- Before you pay: all eight clauses with ₹399, 3 days and 14 days filled in.

**Found and fixed while checking:** the result banners (paid, not completed, renewal stopped) were off screen,
because the page stayed scrolled down at Pay or Stop renewal. Now it scrolls back up (I-11), with a test.

**Not done on the emulator:**
- paying, which would open Razorpay test checkout and change the demo account;
- stopping renewal;
- the pilot banner: the local stack runs with the pilot off, and `docker-compose.yml` doesn't pass the feature
  flags.

`billing_test.dart` and `plus_test.dart` cover these against the fake API, and `BillingTermsTests` covers
`pilotEndsAt`.

**For the native reviewer:** at 200%, "పునరుద్ధరించబడుతుంది" breaks mid-word in the running-plan card. A shorter
phrasing would help.

## Demo script

**Before you start:** the local stack must be running. Sign in as Lakshmi, `9000000001`, code `123456`.

1. Open **Me**, then **Plans and payment**. Read the count, What Plus adds and the two plans. There's no Pay button
   yet.
2. Tap **Plus · monthly**. **Pay ₹… · renews monthly** appears at the bottom.
3. Scroll: read **Our reply promise** and **Before you pay**.
4. Tap **Plus · one week**. The button changes to **Pay ₹…**. Don't pay.
5. With `FEATURE_FREE_PLUS_FOR_ALL=true` and `FEATURE_FREE_PLUS_UNTIL` set, open the screen again. The banner names
   the date, and nothing can be bought.
6. Switch to Telugu and set the phone's text to its largest: nothing is cut off.
