# D · Discovery

**Covers:**
- the bottom bar: Suggestions, Requests, Chats, Me, with a labelled **Updates** button in each tab's top bar;
- Suggestions: today's verified people as vertical cards, each with **Interested**, **Not now** and **Report**;
- a person's card in full (profile detail), with the same three actions;
- the filter sheet, with a live count of the people who fit;
- the empty, needs-badge, paused, loading and error states.

All screens use the design system (`lib/ui/`). The cards show a short 16:9 placeholder: at step 0 the photo is
always hidden, and a 4:5 box pushed the name below the fold. Telugu copy needs native review (`apps/mobile/lib/l10n/glossary.md`).

## Flow

```
App opens ─ Suggestions ─┬─ card ─ See full card ─ Interested · Not now · Report
                         ├─ Filters ─ (live count) ─ Save ─ Suggestions, refreshed
                         └─ Updates (top bar, on every tab)
Bottom bar: Suggestions · Requests · Chats · Me
```

## Behaviour and API changes in this slice

**One API change, committed separately (b728f37):** `POST /v1/discovery/filters/preview` returns `{ "count": n }`
for filters still being edited. It returns a number only and saves nothing. It needs the badge and is rate-limited
per member. Approved in checkpoint 1, decision 3; see `docs/architecture.md`.

| # | Change | Why |
| --- | --- | --- |
| D-1 | **The bottom bar is Suggestions, Requests, Chats, Me**, and the app opens on Suggestions. Suggestions uses a compass, not a heart. "Matches" becomes **Chats**, which is the same list of mutual matches. | Decision 1; audit 8.1 |
| D-2 | **Updates** replaces the floating bell. It's a labelled button in the top bar of every tab, showing "3 new" when there are unread updates. It opens the same notifications list. | Decision 1; audit A6 |
| D-3 | **"Not now"** replaces "Not for me". Under it: "Not now hides {name} for 3 months." This is what a pass does on the server (90 days). Afterwards a line confirms it. | Decision 8 |
| D-4 | **Report** on each suggestion and on the full card, using the existing report sheet. A reported person leaves the list. | Brief: "Like, Not now and Report"; rule "report and block everywhere" |
| D-5 | **See full card:** a new screen shows everything the person shares at this step, each answer with its question, plus what appears later. | Brief, inventory D |
| D-6 | **Filters:** the age range uses **from** and **to** steppers instead of a slider. Languages and the optional community can now be chosen; the API already took them, but the app had no controls. | Decision 10; audit A4; CLAUDE.md filter list |
| D-7 | **Live count** on the filter sheet: "12 people fit these filters", updated as the member changes a filter. At 0 it suggests widening one of them. If the count can't be fetched (offline or rate-limited), it says "Save to see who fits." | Decision 3; audit 8.4 |
| D-8 | **A filter summary** on Suggestions, such as "Hyderabad, within 50 km · Age 35 to 50", so the member sees why these people appear. | Rule "filters that obey" |
| D-9 | **States:** needs the badge (with Start verification), paused (with where to resume), empty (with Change filters), loading (skeleton), and error (Try again). Before, an error was a line of text with no way forward. | Audit 6 |

## Screens

### D0 Bottom bar and Updates

**Bottom bar:** four labelled destinations, always showing their labels:
- Suggestions (`nav-today`, compass);
- Requests (`nav-requests`, inbox);
- Chats (`nav-matches`, speech bubble);
- Me (`nav-me`, person).

The keys are unchanged, so the existing tests still find them.

**Updates** (`open-notifications`) sits in the top bar of each tab, before the language button. It shows an icon,
the word "Updates" and, when there is something unread, the number in a marigold pill. The screen reader hears
"Updates, 3 new, button". At 200% text on a small phone, the two buttons don't fit on one line, so a tab's top
bar wraps them onto a second line (`StepPage.wrapActions`) instead of overflowing.

| Text | English | Telugu |
| --- | --- | --- |
| Tab | Suggestions | సూచనలు |
| Tab | Chats | చాట్‌లు |
| Button | Updates | అప్‌డేట్‌లు |
| Count | {n} new | {n} కొత్తవి |

### D1 Suggestions

**Layout:**
- heading "Today's suggestions";
- the line "Verified people who fit what you are looking for. New suggestions come every day.";
- the filter summary, then **Filters** (`open-filters`);
- a banner after an action (`today-notice`): interest sent, both said yes, or hidden for 3 months;
- one `ProfileCard` per person (`card-<id>`):
  - photo hidden (photos open only when both agree), name and age, city;
  - the badge, last active and reply rate;
  - the one line;
  - **Interested** (`like-<id>`), primary;
  - **Not now** (`pass-<id>`), secondary, with "Not now hides {name} for 3 months." under it;
  - **See full card** (`view-<id>`) and **Report** (`report-<id>`), text actions.

**States:**
- loading: a skeleton card;
- needs the badge (`needs-badge`): an `EmptyState` with **Start verification**;
- paused (`today-paused`): "Your account is paused", with where to resume;
- empty (`today-empty`): "No new suggestions today", with **Change filters** (`empty-filters`);
- error: `ErrorState` with Try again.

| Text | English | Telugu |
| --- | --- | --- |
| Line | Verified people who fit what you are looking for. New suggestions come every day. | మీరు వెతుకుతున్నదానికి సరిపోయే ధృవీకరించిన వ్యక్తులు. ప్రతి రోజూ కొత్త సూచనలు వస్తాయి. |
| Summary | {city}, within {km} km · Age {min} to {max} | {city}, {km} కి.మీ. లోపు · వయసు {min} నుండి {max} |
| Not now | Not now | ఇప్పుడు కాదు |
| Not now hint | Not now hides {name} for 3 months. | "ఇప్పుడు కాదు" అంటే {name} 3 నెలల పాటు కనిపించరు. |
| After Not now | {name} is hidden for 3 months. | {name} 3 నెలల పాటు కనిపించరు. |
| See full card | See full card | పూర్తి కార్డ్ చూడండి |
| Empty | No new suggestions today · Try a wider distance or age range, or come back tomorrow. | ఈ రోజు కొత్త సూచనలు లేవు · దూరం లేదా వయసు పరిధి పెంచి చూడండి, లేదా రేపు మళ్లీ రండి. |
| Paused | Your account is paused · Suggestions come back when you turn off Pause in Me, under Privacy. | మీ ఖాతా ఆపివేయబడింది · "నేను"లో గోప్యత కింద ఆపివేతను తీసేస్తే సూచనలు తిరిగి వస్తాయి. |

### D2 Full card

**Layout:**
- heading: the person's first name;
- the `ProfileCard`, with no actions;
- each answer they share at this step, with its question (`FieldRow`);
- "Photos, family name and phone appear only when you both agree to share them.";
- then **Interested** (`detail-like`), **Not now** (`detail-pass`) with its hint, and **Report**
  (`detail-report`), after the answers rather than pinned. The member reads first, then decides; pinned, the three
  took half the screen at 200% text.

The action happens back on Suggestions, so the list and its banner update in one place.

### D3 Filters

A full-height screen rather than a short sheet: at 200% text, a sheet would scroll inside a scroll, and one
screen is one task.

**Layout:**
- heading "Who you are looking for", and the existing line "Results always stay in your city's state.";
- **City** (`filter-city`, a `PickerField`);
- **How far**: 25, 50, 100 or 200 km (`radius-<km>`, `OptionList`);
- **Age from** (`age-min`) and **Age to** (`age-max`): `NumberStepper`s from 18 to 80. From can't pass To;
- **Languages they speak** (`filter-lang-<code>`, multiple). The helper says "None ticked means any language.";
- **Children** (`children-any`, `children-no_children`, `children-has_children`);
- **Community** (`filter-community`), optional. The helper says "Only people who wrote this same community are
  shown. Leave it empty to see everyone.";
- pinned above **Save** (`save-filters`), a live line (`filter-count`):
  - "Counting…" while the request runs;
  - "{n} people fit these filters", or "1 person fits these filters";
  - "No one fits these filters right now. Try a wider distance or age range.";
  - "Save to see who fits." when the count can't be fetched.

The count is requested 400 ms after the last change, and only the newest answer is shown.

## Accessibility

- Each tab's top bar reads "Updates, N new, button", then the language button.
- Cards read name and age as a heading. The badge, activity and one line follow. The actions are separate
  buttons with full labels: "Interested", "Not now", "See full card", "Report".
- The Not now hint is plain text under the button, not a tooltip.
- The age steppers read "One less: Age from" and "One more: Age from".
- The count is a live region, so TalkBack announces it after a change.
- At 200% text the summary wraps, and nothing scrolls sideways.

## Tests

- **`test/matching_test.dart`:** the existing discovery tests, updated. Added:
  - the app opens on Suggestions;
  - Not now shows its hint and the hidden-for-3-months line;
  - Report from a card and from the full card;
  - the full card's actions;
  - the filter steppers keep From at or below To;
  - the live count, its zero state and its unavailable state;
  - languages and community are saved;
  - the empty, paused and error states;
  - Updates shows the unread count.
- **`test/ui/screens/d_discovery_golden_test.dart`:** every screen and state, in English and Telugu, at 100% and
  200% text.
- **`test/ui/screens/d_discovery_a11y_test.dart`:** the same screens against the tap-target, label and contrast
  guidelines.

## Screenshots

- `D/screens-en-100.jpg` and `D/screens-te-200.jpg`: the goldens, rendered with the app's real fonts.
- `D/emulator.jpg`: the emulator against the local API. Discovery screens aren't secure, so these are real
  screenshots: needs badge (Kamala), Suggestions, a card's actions, the full card, the filters, a narrow band and
  zero (Suresh).

**Checked on the emulator against the local API**, by reading the accessibility tree:
- the app opens on Suggestions. The bar reads Suggestions, Requests, Chats, Me, and the top bar reads "Updates, 1
  new";
- Kamala, whose verification is in review: "Get your badge first", with Continue verification;
- Suresh (`9000000004`): the filter summary "Hyderabad, within 50 km · Age 34 to 54", Lakshmi and Anitha as cards,
  each read as one item, then Interested, Not now with its hint, See full card and Report;
- the full card: three answers with their questions, the line about what comes later, then the actions;
- filters against the new endpoint: 422 people, then 402 after one step of Age from, then 20 at 54 to 54. A
  community nobody wrote gives zero. Back without saving left the summary at 34 to 54: nothing saved.

**Found and fixed during the check:**
- the zero line said "Try a wider distance or age range" when the community was the cause. It now says "Try
  widening one of them";
- the card's 4:5 locked placeholder pushed the name below the fold, so it is now 16:9 (seen in the goldens).

**Not done on the emulator, on purpose:** Interested, Not now and Report. Each would change the shared demo data
(Lakshmi and Anitha are Suresh's demo suggestions, and a pass hides them for 90 days). They are covered by the
widget tests against the fake API and by the existing API tests for like, pass and report.

## Demo script

**Before you start:** the local stack must be running, rebuilt with this change (`docker compose ... up -d --build`).
Sign in as Suresh, `9000000004`, code `123456`, whose suggestions are seeded. See `docs/local-testing.md`.
Steps 4 and 6 change the demo data: a pass hides the person for 90 days.

1. Open the app. It opens on **Suggestions**. The bottom bar reads Suggestions, Requests, Chats, Me.
2. Look at the top bar: **Updates** is there on every tab, with "N new" if anything is unread.
3. On Suggestions, read the filter summary under the heading.
4. On the first card, read the line under **Not now**. Tap **Not now**: the card goes, and a line says the person
   is hidden for 3 months.
5. On the next card, tap **See full card**. Each answer shows with its question. Go back.
6. Tap **Interested**: "We let them know you are interested."
7. Tap **Filters**. Change **Age to** with **−** and **+**. The count line updates.
8. Choose 25 km and a narrow age range until the count reaches 0. It suggests widening. Widen again, then **Save**.
   Suggestions reload with the new summary.
9. Switch to Telugu and set the phone's text to its largest: nothing is cut off.
