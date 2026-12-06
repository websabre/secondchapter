# UI redesign: owner decisions

## Checkpoint 1 (audit), 2026-12-05

1. **Bottom bar.** Suggestions, Requests, Chats, Me.
   - The app opens on Suggestions.
   - The heart icon is replaced (Suggestions uses a compass).
   - Notifications move to a labelled "Updates" button in the top bar of each tab.
2. **Payments.** The Plus UI treats the payment method as a swappable component, not tied to Razorpay. Play
   Billing becomes its own milestone before Play submission.
3. **API, additive only.** One commit each, with tests and OpenAPI:
   - `pilotEndsAt` on the plan screen;
   - a filter-preview count (a number only, rate-limited);
   - `lastMessage` and `unread` on the match list (participants only);
   - `minAppVersion` and `maintenance` on `/v1/status`.
4. **Chat offline.** "Not sent. Tap to try again", keeping the typed text. No outbox yet.
5. **Dependencies.**
   - Bundle Noto Sans and Noto Sans Telugu, only the weights used (Regular and SemiBold).
   - Add `share_plus` for the export: show a readable summary first, warn before sharing, delete the temporary
     file afterwards.
6. **Onboarding progress** is kept in app-private storage and cleared after submit or sign-out.
7. **Badge text** is "Marital status verified", with the detail on tap.
8. **Pass label** matches the real behaviour: a pass hides the person for 90 days (`Pass.Lifetime`). The button is
   "Not now", with "Not now hides {name} for 3 months" under it.
9. **Release build test.** A test fails if test-mode copy ("Test mode", "Simulate") can appear in a release build.
10. **Filters.** The age range uses from/to steppers instead of a slider.
11. **The Me tab** is grouped into sections.

## Checkpoint 2 (token sets), 2026-12-05

The owner chose **A, Teal and marigold**, as recommended. Set B and the candidate preview test are deleted. The
renders stay in `tokens/` as the record of the choice.

## Checkpoint 3 (design system), 2026-12-05

Approved by the owner ("please go ahead"). Slices start with A.

## Slice A (first run and sign-in)

Approved by the owner ("please go ahead with slice B"), 2026-12-05.

## Slice B (Clear-to-Match)

Approved by the owner ("please go ahead with slice C"), 2026-12-05.

## Slice C (Profile)

Approved by the owner ("please go ahead with slice D"), 2026-12-05.

## Slice D (Discovery)

Built per decision 1 (bottom bar and Updates), decision 3 (the filter count, API commit b728f37), decision 8 (Not
now) and decision 10 (age steppers). Approved by the owner ("please go ahead with slice E"), 2026-12-06.

## Slice E (Matches and the Reveal Ladder)

Built per decision 3 (`lastMessage` and `unread` on the match list, API commit fd46423). Approved by the owner
("start slice F"), 2026-12-06, with E-Q1 decided: Chats are ordered by most recent activity (a separate API
commit).

## Slice F (Requests)

Built with no API change. Approved by the owner ("please go ahead with slice G"), 2026-12-06.

## Slice G (Chat)

Built with no API change, including decision 4 ("Not sent. Tap to try again"). Approved by the owner ("go ahead
with slice H"), 2026-12-06.

## Slice H (Me and settings)

Built with no API change, including decision 5 (a readable summary, a warning before sharing, and the file deleted
afterwards) and decision 11 (Me in sections). Dependencies: `share_plus` and `path_provider`, both BSD-3-Clause.
Approved by the owner ("fix the picker cache and go ahead with slice I"), 2026-12-06. The picker-cache fix is its
own commit (e685820).

- **H-Q1, notification switches.** None are shown, because there are no phone notifications to switch. They come
  with push.
- **H-Q2, "cancel the Play subscription".** The delete screen says renewal stops instead, because payment is
  Razorpay (decision 2). The Play link comes with the Play Billing milestone.

## Slice I (Plus)

Built: `screens/I-plus.md`, with screens in `screens/I/`. Includes decision 2
(Razorpay through the swappable `PaymentLauncher`; Play Billing later) and decision 3 (`pilotEndsAt`, API commit
1816248). No dependency.

- **I-Q1, decided 2026-12-06:** no reply guarantee while free Plus is on. The API leaves it out unless the member is
  on a paid plan (8c58043); the pilot screen shows the 25 daily suggestions and "The reply guarantee comes with paid
  plans."
- **I-Q2, decided 2026-12-06:** the pilot runs 8 weeks from the first real members, set by `FEATURE_FREE_PLUS_UNTIL`
  once the launch date is known; there's no date in code, and no date on the banner until it is set. A reminder 7
  days before the end is designed in `docs/billing/plan-terms.md`, to be built before launch.

Approved by the owner with these decisions ("then go ahead with slice J"), 2026-12-06.

## Slice J (Support and safety)

Built: `screens/J-support-safety.md`, with screens in `screens/J/`.

- **J-Q1, decided 2026-12-06:** My reports names the reported member (`reportedFirstName`, only to the reporter), or
  "A member who has left". API commit 19ed8f7, app commit d440755.
- **J-Q2, decided 2026-12-06:** tap-to-call buttons for 112 and 1930 that open the dialler with the number filled in
  and never call by themselves; a copy-number fallback when there is no dialler. Dependency: `url_launcher`
  (BSD-3-Clause). The Android manifest gains `tel` VIEW and DIAL entries under `<queries>`.
- **J-Q3, open:** reports are deleted with the reported member's account (`docs/open-questions.md`).

Approved by the owner with J-Q1 and J-Q2 ("then go ahead with slice K"), 2026-12-06.

## Slice K (System states)

Built: `screens/K-system-states.md`, with screens in `screens/K/`. API commit
ef4cda5 (`minAppVersion`, `maintenance`, `maintenanceUntil` on `/v1/status`, decision 3). No new dependency. Open:
K-Q1 (an in-app offline banner needs `connectivity_plus`).

Approved by the owner ("please continue"), 2026-12-06. K-Q1 stays open; until it is decided, each screen keeps its
own "No internet connection" with Try again.

## Slice W (Promo site)

Built: `screens/W-promo-site.md`, with screens in `screens/W/`. The web uses the app's tokens in Tailwind's `@theme`
under the same names. Icons are Material paths inlined by `src/components/Icon.astro` (Apache-2.0, no package). The
WhatsApp share button uses a generic share icon, not WhatsApp's logo. The hero drawing is decorative and shows no
person. Telugu copy needs native review (already listed in `docs/open-questions.md`).

Awaiting the owner's review.
