# Mobile UI audit (Step 0 of the redesign)

Date: 2026-12-05. Scope: every screen under `apps/mobile/lib`, read against `CLAUDE.md`, `docs/spec.md`,
`docs/brief.md` and the redesign brief. No UI has been changed yet.

**Summary.** The app does everything the spec asks for, and its accessibility basics are better than average:
- a shared one-task screen layout;
- 56dp buttons;
- 200% text tests on 13 screens;
- labelled navigation;
- the secure flag on photo screens.

It is a working prototype, not a designed product. The problems fall into six groups:
1. **No design system.** One `StepScaffold`, one theme file and ad hoc spacing. Seven text styles are used, two of
   them Material defaults, and one of those is 12sp.
2. **Discovery leads with hearts.** The Today tab icon is a heart, and suggestion cards stack two full-width buttons.
3. **The Me tab is a stack of seven buttons.** Settings, support, plan and deletion are mixed together in one list.
4. **Lists have no error state.** Six screens wait forever when the network fails.
5. **Copy:** some jargon ("Clear-to-Match"), some test copy, a placeholder line still visible, and dates that are
   not localised.
6. **Nothing shows who can see what.** That is principle 3, and today it lives only on a separate "Visibility"
   screen of dropdowns.

**Twelve items in the brief need a behaviour or API change** (section 8). Per the brief, I have listed them and
not designed around them.

## 1. Screens and routes

Navigation is a stage machine (`AppState.stage` in `app.dart`) plus imperative `Navigator.push` calls. There are no
named routes and no deep links.

| # | Screen | File | Reached from | Purpose |
| --- | --- | --- | --- | --- |
| 1 | Loading | `app.dart` | App start | Spinner while the session loads |
| 2 | LanguageScreen | `onboarding/sign_in_flow.dart` | First run | Two buttons: తెలుగు, English |
| 3 | SignInFlow: phone | `sign_in_flow.dart` | Stage signedOut | Phone number, "Send code" |
| 4 | SignInFlow: code | `sign_in_flow.dart` | After sending | 6-digit code, resend timer, SMS fallback, change number |
| 5 | UnlockScreen | `sign_in_flow.dart` | App open, biometric on | Fingerprint, or sign in again |
| 6 | ConsentScreen | `onboarding/profile_flow.dart` | Stage consent | Server consent text, "I agree" |
| 7 | IdentityFlow: name | `profile_flow.dart` | Stage identity | Name |
| 8 | IdentityFlow: gender | `profile_flow.dart` | Step 2 | Two buttons |
| 9 | IdentityFlow: date of birth | `profile_flow.dart` | Step 3 | Day, month, year; the age gate is on the server |
| 10 | MessageScreen | `profile_flow.dart` | Stage underage or deleted | Under-18 block; deletion done |
| 11 | HomeShell | `home/home_shell.dart` | Stage home | Four tabs and a notification button |
| 12 | TodayScreen | `matching/matching_screens.dart` | Tab "Today" | Suggestion cards, Interested or Not for me, filters |
| 13 | FiltersScreen | `matching_screens.dart` | Today, Filters | City, radius, age range slider, children |
| 14 | RequestsScreen | `matching_screens.dart` | Tab "Requests"; notifications | Received or sent, status, history, accept or decline |
| 15 | MatchesScreen | `matching_screens.dart` | Tab "Matches" | List: name, open step |
| 16 | MatchScreen | `matching_screens.dart` | A match; notifications | Photos, chat button, card, Reveal Ladder, end, report, block |
| 17 | ChatScreen | `messaging/messaging_screens.dart` | MatchScreen | Thread, safety tip, blocked-message notice |
| 18 | NotificationsScreen | `messaging_screens.dart` | Floating bell button | List; each opens its item |
| 19 | Report sheet | `messaging_screens.dart` | MatchScreen | Reason, note, "also block" |
| 20 | MyReportsScreen | `messaging_screens.dart` | Me; notifications | Reports and outcomes |
| 21 | SupportScreen | `messaging_screens.dart` | Me | New ticket form and a ticket list on one screen |
| 22 | TicketScreen | `messaging_screens.dart` | Support; notifications | Conversation and reply |
| 23 | HomeScreen ("Me") | `home/home_screen.dart` | Tab "Me" (default tab) | Greeting, verification card, 7 buttons, settings, sign out, delete |
| 24 | VerificationFlow (about 12 states) | `verification/verification_flow.dart` | Me; notifications | Consent, claim, identity check, human review, document, submit, outcomes, appeal |
| 25 | ProfileScreen | `profile/profile_screens.dart` | Me | Hub with 5 sections |
| 26 | DetailsScreen | `profile_screens.dart` | Profile | Family name, city, languages, community |
| 27 | ChapterCardScreen | `profile_screens.dart` | Profile | 6 or 7 questions, one per screen |
| 28 | OneLineScreen | `profile_screens.dart` | Profile | One line, its status, appeal |
| 29 | PhotosScreen | `profile_screens.dart` | Profile; notifications | Photos, status, reason, appeal, delete |
| 30 | VisibilityScreen | `profile_screens.dart` | Profile | One dropdown per field: when it becomes visible |
| 31 | PlanScreen | `billing/plan_screen.dart` | Me; notifications | Live count, pilot card or plans, terms, current plan, stop renewal |
| 32 | PrivacyScreen | `privacy/privacy_screen.dart` | Me | Pause, consents and withdrawal, export (shown as raw JSON) |
| 33 | FeedbackScreen and prompt | `feedback/feedback_screen.dart` | Me; monthly prompt | 5 answers, a note, "contact me" |

## 2. Navigation map

```
Loading ─┬─ LanguageScreen ─ SignInFlow (phone ⇄ code) ─┬─ ConsentScreen ─ IdentityFlow (name → gender → DOB)
         │                                              │                              └─ underage → MessageScreen
         ├─ UnlockScreen ───────────────────────────────┤
         └──────────────────────────────────────────────┴─ HomeShell
HomeShell: [Today] [Requests] [Matches] [Me]  + floating bell → Notifications → (Match | Requests | Verification |
                                                                                 Photos | MyReports | Ticket | Plan)
  Today → Filters
  Matches → MatchScreen → Chat | Report sheet | Block dialog | End match
  Me → Verification | Profile (Details, Chapter Card, One line, Photos, Visibility) | Plans | Support → Ticket |
       My reports | Privacy | Feedback | biometric switch | Sign out | Delete (dialog)
```

Findings:
- **The app opens on "Me"** (`_tab = 3`), not on the people waiting for the member.
- **Notifications sit behind an icon-only floating button** at the bottom right. It overlaps list content and has
  only a tooltip for a label.
- **The bottom bar uses a heart icon for "Today".** Its labels differ from the brief's bar (see 8.1).
- **There's no visible progress in onboarding,** for example "Step 2 of 3". The name, gender and date of birth are
  kept in memory only, so closing the app loses them.
- **Back works through `Navigator`.** On the verification flow, back leaves the whole flow rather than going one
  step back.
- **Requests opens as a new route from a notification** but as a tab from the bar. The two copies don't share
  state.

## 3. Visual inconsistencies

| Area | Finding |
| --- | --- |
| Tokens | None. `app_theme.dart` has 3 colours and 5 text styles; everything else is inline. |
| Colour | `ColorScheme.fromSeed(rust #8A3B12)` derives every other colour automatically, so containers, error and secondary are unreviewed. There are 2 hard-coded grey placeholders (`0xFFE0E0E0`). |
| Type | 7 text styles in use. `titleLarge` is used 31 times as a "bold label". `titleMedium` (16sp) and `bodySmall` (**12sp**, the chat "Sent/Seen" text) are Material defaults, below the 16sp floor. No font family is set: Roboto plus the system Telugu fallback, with no Noto Sans. |
| Spacing | Gaps of 4, 6, 8, 12, 16, 24 and 32. Padding of 12 or 16 inside cards and 24 on screens. Values of 6 and 12 break an 8dp grid. |
| Buttons | Several screens have more than one filled (primary) button: each Today card, each received request, MatchScreen (chat plus a ladder step), Support (in the middle of the content), Feedback (in the body, not at the bottom). "Me" stacks 7 equal outlined buttons. |
| Cards | `Card` default elevation in some places and `Card` with `ListTile` in others. No shared radius. |
| Status | Request status is bold text, photo status is `titleLarge`, line status is `titleLarge`. There's no pill or icon pattern. |
| Photos | Square corners. The MatchScreen strip is a fixed `height: 280`, and the own photo is 4:5 with a grey box on error. |
| Dialogs | 4 `AlertDialog`s with different button orders. Delete and block use red `TextButton`s with no stated consequence on the button. |
| Icons | Mixed outlined and filled. Most are decorative with `semanticLabel: ''` (correct), but the bell and verified icons stand alone without visible text. |

## 4. Accessibility problems

Already good:
- tested at 200% text on 13 screens in both languages;
- tap-target, label and contrast guideline tests on the same screens;
- 56dp minimum buttons;
- live regions on errors;
- labelled bottom bar.

| # | Problem | Where |
| --- | --- | --- |
| A1 | 12sp text: "Sent" and "Seen" under chat bubbles | ChatScreen |
| A2 | 16sp `titleMedium` used for plan and consent subheads; also below the 18sp body the brief asks for | Plan, Privacy |
| A3 | Not covered by the 200% and guideline tests: phone, code, consent, name, gender, DOB, unlock, filters, Chapter Card, photos, visibility, details, one line, ticket, my reports, report sheet | 16 screens |
| A4 | Age range uses a `RangeSlider`: hard to drag with shaky hands, and announced as two unlabelled values | Filters |
| A5 | Visibility uses `DropdownButton` with its label as a separate `Text`, so it is not associated for TalkBack | Visibility |
| A6 | Icon-only floating notification button. Its unread count badge is read as a bare number. | HomeShell |
| A7 | Fixed sizes that don't scale with text: photo strip 280dp, chat bubble max width 320dp, fingerprint icon 96dp | Match, Chat, Unlock |
| A8 | The verified state on a suggestion card is an icon only (with a label for TalkBack, but nothing visible) | ProfileCardView |
| A9 | Meaning shown by colour: blocked chat notice, delete and block buttons, and error text are red text only, with no icon or heading | Chat, Me, Match |
| A10 | Motion: none custom, but `CircularProgressIndicator` everywhere and no skeletons. The reduced-motion setting is not read. | All |
| A11 | Primary actions in the top half: Filters (top left), Today's actions inside each card, Support send in the middle | Today, Support |
| A12 | Date of birth is three free text fields with no example format; the error appears only after "Finish" | DOB |
| A13 | Focus order: on MatchScreen, TalkBack reaches Chat before the person's details, and the Reveal Ladder comes after a long card | MatchScreen |

## 5. Copy that is cold, unclear or jargon

| Where | Now | Problem |
| --- | --- | --- |
| Me | "Your account is ready. Verification and matches are coming next." | Placeholder from M2, still shown |
| Badge | "Clear-to-Match verified" | Internal brand term; reads as jargon to a 60-year-old. Suggest "Verified: free to marry". |
| Verification | "Start verification", "Verification" | Fine but formal; "Check my status" is warmer |
| Identity check | "Test mode: no real check runs." and "Simulate: check passed" | Test-only text. Must never reach production (it is behind the fake provider today). |
| Today | "Interested" / "Not for me" | "Not for me" is final and slightly cold; the brief asks for "Not now" |
| Card | "Replies to 42%" | Awkward; suggest "Usually replies (42%)" |
| Requests and others | "Nothing here yet." / "Nothing new." | No explanation of what will appear, or what to do |
| Reports | "We are looking into it. Answer by {when}." | `{when}` is `DateTime.toString().substring(0,16)`: `2026-12-06 14:30`, not localised |
| Requests | History dates `d/m/yyyy hh:mm` built by hand | Not localised; no "today" or "yesterday" |
| Privacy | Export shows the raw JSON on screen | Unusable for the audience |
| Errors | "Something went wrong. Please try again." used for every unknown error | Doesn't say what to do if it repeats |
| Consent | "I agree" over a long server text | No summary, and agreeing is all or nothing (see 8.7) |

The tone is otherwise good: plain, active and never blaming. The wording for divorced, widowed and separated people
is neutral throughout. All 407 Telugu strings exist, but none is marked "needs native review", and there is no
glossary.

## 6. Missing states

| Screen | Loading | Empty | Error | Offline |
| --- | --- | --- | --- | --- |
| Today | spinner | yes | yes | generic error |
| Requests | spinner | "Nothing here yet." | **none: an exception leaves the spinner forever** | none |
| Matches | spinner | yes | **none** | none |
| Notifications | spinner | "Nothing new." | **none** | none |
| My reports | spinner | **none: blank screen** | **none** | none |
| Support tickets list | none | none | **none** | none |
| Ticket | spinner | n/a | **none** | none |
| Chat | none | **none: empty thread with no prompt** | send errors only | no queue, no indicator |
| Privacy consents | none | n/a | **none** | none |
| Plan | spinner | handled | **none on load** | none |
| Profile hub, Verification | spinner | n/a | yes | generic error |
| App-wide | Offline, maintenance, force-update and "session expired" screens don't exist. Expiry signs the member out silently to the phone screen. | | | |

Retry exists nowhere: an error needs leaving and re-entering the screen.

## 7. Against the eight design principles

| Principle | Today |
| --- | --- |
| 1 Calm, not gamified | Mostly met. No swiping, streaks or countdowns. **But:** the heart icon on the Today tab, and the "matched" message is plain text. |
| 2 Trust visible | Partly met. The badge, last active and reply rate are on cards. The deletion promise appears only inside verification. |
| 3 Control visible | **Not met.** Who-sees-what lives on a separate dropdown screen. Chapter Card questions don't show their step. The member's own card can't be previewed, although the API has `GET /v1/me/profile/preview?rung=`. |
| 4 One task, one primary | Partly met. See the buttons row in section 3. |
| 5 Older users first | Mostly met, with gaps A4, A6 and A11. |
| 6 Honest money | Met for prices, renewal, cancel and live count. Billing method is open (8.2). |
| 7 Dignity | Met. |
| 8 Telugu equal | Met for strings and 200% tests. No Telugu font and no line-height check beyond the 200% fit test. |

## 8. Changes the brief needs that are not presentation-only

Listed here, as the brief asks, rather than designed around. Each needs your decision before its slice.

| # | Brief asks | Why it is more than UI | Options |
| --- | --- | --- | --- |
| 8.1 | Bottom bar "Matches, Requests, Chats, Me" | In the spec and API, a **match** is mutual. The brief's "today's matches" means daily suggestions. Renaming the suggestion tab "Matches" would make the same word mean two things across app, notifications, support and runbook. | (a) **Suggestions · Requests · Chats · Me** (recommended): Chats is the current Matches list, with the ladder inside each. (b) Keep the brief's words and rename "match" everywhere else. |
| 8.2 | Play billing sheet; cancel via Play | The app uses Razorpay Checkout and its own cancel endpoint. Play Billing is a new provider, a server verification path and new endpoints. It is the open policy question in `docs/open-questions.md`. | Design the Plus screens for the current Razorpay flow now; add Play Billing as its own milestone once decided. |
| 8.3 | Pilot banner "with its end date" | The API has `freePlusForAll` but no end date. | Add `pilotEndsAt` to the plan screen response (small API change), or show the banner without a date. |
| 8.4 | Filter sheet shows the result count | The count exists only for **saved** filters (`liveMatchingProfiles` on the plan screen). A live count while editing needs a new endpoint, such as `POST /v1/discovery/filters/preview`. | Add the endpoint, or show the count after saving. |
| 8.5 | Chats list (previews, unread) | `GET /v1/matches` has no last message, time or unread count. | Add `lastMessage` and `unread` to the match list item, or show names and the open step only. |
| 8.6 | Offline queue indicator in chat | There is no offline send queue. Messages are sent at once, and a failure shows an error. | Build a local outbox with retry (behaviour change, uses the existing idempotency `clientKey`), or show "Not sent. Tap to try again". |
| 8.7 | Consent with separate toggles, nothing pre-ticked | The server has one account consent text per version. Separate toggles mean separate purposes, which is counsel's open question. | Present today's single consent as one unticked box plus button (no API change). Split purposes later if counsel asks. |
| 8.8 | Onboarding saved at every step | `PUT /v1/me/identity` takes name, gender and DOB together, and identity edits are audited and re-checked. Saving each step to the server changes that rule. | Save progress **on the device** (no API change). |
| 8.9 | Maintenance and force-update screens | No API reports a minimum app version or a maintenance flag. | Add `minAppVersion` and `maintenance` to `GET /v1/status` (small API change). |
| 8.10 | Delete account: link to cancel the Play subscription | Only true with Play Billing (8.2). Today deletion stops Razorpay renewal automatically. | Follow 8.2. |
| 8.11 | Data export usable by a person | Saving or sharing a file needs a share plugin (`share_plus`, BSD-3, permissive). That's a new dependency. | Add `share_plus`, or show a readable summary instead of JSON. |
| 8.12 | Noto Sans and Noto Sans Telugu | Bundling font files (SIL Open Font License, permissive) adds about 1 to 2 MB to the app. | Bundle both, which I recommend; the OFL allows it. |

Not blockers, but worth knowing:
- Discovery cards have **no photo at rung 0** by design: photos start blurred at rung 1. "Rounded photos" therefore
  applies to matches; suggestion cards show a clearly explained locked placeholder.
- The server already makes the blurred photo variant, as the performance rule asks.
- Withdrawing a **sent like** has no endpoint. Withdrawing a ladder step does.

## 9. Constraints for the redesign

- **Keep the 59 widget tests green.** They find widgets by 53 keys (for example `nav-today`, `like-u2` and
  `open-chat`). I'll keep every key on the redesigned widget that does the same job.
- **No API contract changes** except those you approve from section 8.
- **Telugu:** every new string is added in both ARB files, with "needs native review" in its description.

## 10. Decisions needed before Step 2 (token sets)

1. Bottom bar wording: 8.1 (a) or (b).
2. Plus screens: design for Razorpay now (8.2)?
3. Which of the small API changes to allow: 8.3 pilot end date, 8.4 live filter count, 8.5 chat previews, 8.9 app
   version and maintenance.
4. Chat offline: outbox (8.6) or "tap to retry"?
5. Dependencies: Noto fonts bundled (8.12), `share_plus` (8.11).
