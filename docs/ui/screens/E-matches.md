# E · Matches and the Reveal Ladder

**Covers:**
- the **Chats** tab: every mutual match, with its newest message, the unread count and whether they asked to share
  more;
- one match: their card at the step you have both opened, then **Chat**;
- the **Reveal Ladder**, four steps, each opened only when both agree, and closed again by either;
- ending a match, reporting and blocking, each saying what happens first.

The chat itself is slice G. All screens use the design system (`lib/ui/`). The match screen runs under Android's
secure flag, because it shows photos. Telugu copy needs native review (`apps/mobile/lib/l10n/glossary.md`).

## Flow

```
Chats ─ row ─ Match ─┬─ Chat (slice G)
                     ├─ Reveal Ladder: Share · Agree · Stop sharing (asks first)
                     └─ End this match (asks first) · Report · Block (asks first)
```

## Behaviour and API changes in this slice

**One API change, committed separately (fd46423):** each item of `GET /v1/matches` gains `lastMessage` (text cut to
120 characters, `sentAt`, `mine`) and `unread`. This is additive and approved in checkpoint 1, decision 3. Only
the two members see them. The list order is unchanged (newest match first); see open question E-Q1.

| # | Change | Why |
| --- | --- | --- |
| E-1 | **Chats rows** show the newest message ("You: …" when it is yours), its time, an unread count, and "Asks to share more" when they have agreed to a step you haven't. A new match says "Say hello. Chat is always free." | Brief: chats list with previews and unread; audit 8.5 |
| E-2 | **Rows show the first letter of the name, not a photo.** That keeps photos off the tab, which has no secure flag. Photos stay on the match screen, which has one. | Security rule: secure flag on photo screens |
| E-3 | **The match screen leads with the person**: their photo at the open step (blurred or clear), name, age, city, the badge and their one line. Then every answer they share at this step, with its question, and from step 3 their family name and phone. **Chat** is the main action, pinned. | Brief, inventory E; principle 3 |
| E-4 | **Each ladder step says what it shows** ("You see each other's photos, clear."), its state in words with an icon, and the one action that fits: Share, Agree, or Stop sharing. A step that can't open yet says which step comes first. | Principle 3: you decide what they see and when |
| E-5 | **Stop sharing asks first**, in plain words: they no longer see it, and the steps after it close too. Before, it closed at once. The server closes every higher step (`Match.Withdraw`). | Dignity and control; no surprises |
| E-6 | **End this match asks first**: you no longer see each other, the chat closes, and it can't be undone. Before, one tap ended it. | Same; audit 3 (dialogs) |
| E-7 | **Block** uses the design-system confirmation, with its consequence and a red button. The keys are unchanged (`block`, `block-yes`). | Audit A9 |
| E-8 | **States:** the Chats tab has a loading skeleton, an error with Try again, and an empty state with **See suggestions**. A match that has ended says so instead of showing an empty screen. | Audit 6 |

## Screens

### E1 Chats

**Layout:**
- heading "Chats";
- the line "People who said yes to you too. Chat is always free.";
- one row per match (`match-<id>`):
  - a circle with the first letter of the name;
  - the name, and on the same line the time of the newest message (a time today, "Yesterday", or a date);
  - the newest message, or "Say hello. Chat is always free.";
  - "Asks to share more", in marigold with an icon, when they have asked;
  - the unread count in a pill, read as "2 unread messages".

**States:**
- loading: a skeleton list;
- error: `ErrorState` with Try again;
- empty: "No chats yet", the existing line, and **See suggestions**, which switches to the Suggestions tab.

| Text | English | Telugu |
| --- | --- | --- |
| Line | People who said yes to you too. Chat is always free. | మీకు కూడా అవును అన్నవారు. చాట్ ఎప్పుడూ ఉచితం. |
| Yours | You: {text} | మీరు: {text} |
| No message yet | Say hello. Chat is always free. | నమస్కారం చెప్పండి. చాట్ ఎప్పుడూ ఉచితం. |
| Unread | {n} unread message(s) | {n} చదవని సందేశాలు |
| Yesterday | Yesterday | నిన్న |
| Empty | No chats yet | ఇంకా చాట్‌లు లేవు |
| Action | See suggestions | సూచనలు చూడండి |

### E2 Match

**Layout:**
- heading: their first name;
- the `ProfileCard`, with the first photo at the open step (`photo-blurred` or `photo-clear`), the badge, last
  active, reply rate and their one line. More photos follow in a row;
- "What {name} shares with you": each answer with its question (`FieldRow`). From step 3, their family name and
  phone (`other-phone`);
- the ladder (E3);
- **End this match** (`close-match`), **Report** (`report`) and **Block** (`block`), as text actions at the end;
- pinned: **Chat** (`open-chat`).

**Ended:** "This match has ended", with a line saying the chat is closed, and no actions.

### E3 Reveal Ladder

**Layout:**
- heading "What you share with each other", and the line "Each step opens only when you both agree. Either of you
  can stop sharing at any time.";
- the `RungIndicator` (N of 4);
- four `LadderStep`s (`rung-<n>`), each with:
  - the step number in a circle, and its name;
  - what it shows;
  - its state, in words with an icon: Shared by both of you · You agreed. Waiting for them. · They would like to
    share this. · Not shared · Opens after {previous step};
  - one action: **Share** or **Agree** (`agree-<n>`), or **Stop sharing** (`withdraw-<n>`), which asks first.

| Text | English | Telugu |
| --- | --- | --- |
| Line | Each step opens only when you both agree. Either of you can stop sharing at any time. | మీరిద్దరూ ఒప్పుకున్నప్పుడే ప్రతి దశ తెరుచుకుంటుంది. మీలో ఎవరైనా ఎప్పుడైనా పంచుకోవడం ఆపవచ్చు. |
| Step 1 | You see each other's photos, blurred. | మీరు ఒకరి ఫోటోలు ఒకరు మసకగా చూస్తారు. |
| Step 2 | You see each other's photos, clear. | మీరు ఒకరి ఫోటోలు ఒకరు స్పష్టంగా చూస్తారు. |
| Step 3 | You see each other's family name and phone number. | మీరు ఒకరి ఇంటి పేరు, ఫోన్ నంబర్ ఒకరు చూస్తారు. |
| Step 4 | You see each other's full Chapter Card. | మీరు ఒకరి పూర్తి చాప్టర్ కార్డ్ ఒకరు చూస్తారు. |
| Later | Opens after {step}. | {step} తర్వాత తెరుచుకుంటుంది. |
| Stop, title | Stop sharing {step}? | {step} పంచుకోవడం ఆపాలా? |
| Stop, what happens | {name} will no longer see it, and the steps after it close too. You can share again later. | {name} ఇక దీన్ని చూడలేరు, దీని తర్వాతి దశలు కూడా మూసుకుంటాయి. తర్వాత మళ్లీ పంచుకోవచ్చు. |
| End, title | End this match with {name}? | {name}తో ఈ సంబంధాన్ని ముగించాలా? |
| End, what happens | You will no longer see each other, and the chat closes. This can't be undone. | మీరు ఇక ఒకరినొకరు చూడలేరు, చాట్ మూసుకుంటుంది. దీన్ని వెనక్కి తీసుకోలేరు. |
| Block, title | Block {name}? | {name}ను బ్లాక్ చేయాలా? |
| Block, what happens | Neither of you will see the other again, anywhere in the app. | మీరిద్దరూ ఇక యాప్‌లో ఎక్కడా ఒకరినొకరు చూడలేరు. |
| Ended | This match has ended · The chat is closed. | ఈ సంబంధం ముగిసింది · చాట్ మూసివేయబడింది. |

## Shared pieces (design system)

- **`ChatRow`:** a list row for a conversation, with the initial, name, time, a preview, an optional note line and an
  unread pill. Read as one item: "Ravi, Yesterday, You: See you soon, 2 unread messages, button".
- **`LadderStep`:** one Reveal Ladder step: number, name, what it shows, state with icon, and an action slot.
- `showConfirmDialog` gains an optional `confirmKey`, so Block keeps its existing `block-yes` key.

## Open questions

- **E-Q1:** should Chats be ordered by the newest message rather than the newest match? It needs a server change to
  the order of `GET /v1/matches`, which isn't additive, so it isn't in this slice. It's listed in
  `docs/open-questions.md`.

## Accessibility

- Rows read as one item, with the unread count in words.
- Each ladder step reads its name, what it shows and its state, then the action button.
- Stop sharing, End and Block confirm in a dialog that lists the consequence and puts the destructive button in red,
  with an icon.
- The time on a row is text, not colour, and the unread pill has a text label.

## Tests

- **`test/matching_test.dart`:** the existing ladder and block tests, updated. Added:
  - Chats rows show the preview, "You:", the time and the unread count;
  - a new match says "Say hello";
  - the empty state's See suggestions switches tabs;
  - the error state's Try again;
  - Stop sharing asks first, and Cancel keeps the step;
  - End this match asks first;
  - the ended state.
- **`test/ui/screens/e_matches_golden_test.dart`:** every screen and state, in English and Telugu, at 100% and 200%
  text.
- **`test/ui/screens/e_matches_a11y_test.dart`:** the same screens against the tap-target, label and contrast
  guidelines.

## Screenshots

- `E/screens-en-100.jpg` and `E/screens-te-200.jpg`: the goldens, rendered with the app's real fonts.
- `E/emulator.jpg`: Chats on the emulator against the local API, in English and Telugu. The match screen has the
  secure flag, so Android captures it as a black image (checked: every pixel is black). It isn't in the sheet; the
  goldens show it.

**Checked on the emulator against the local API**, as Lakshmi (`9000000001`), by reading the accessibility tree:
- Chats reads each row as one item, from the new API fields: "Ravi, Yesterday, Yes, near the metro station. Would
  you like to talk a little more here first?, 2 unread messages", and Suresh's row with today's time. In Telugu:
  "నిన్న" and "2 చదవని సందేశాలు";
- Ravi's match: the card, three answers with their questions, then the ladder. Step 1 "Shared by both of you"
  with Stop sharing; step 2 "Not shared" with Share; steps 3 and 4 "Opens after …"; then End this match, Report and
  Block, with Chat pinned;
- End this match and Stop sharing each open a dialog that says what happens. Cancel closed each, and step 1 was
  still shared.

**Not done on the emulator, on purpose:** Share, Agree, confirming Stop sharing or End, Report and Block. Each would
change the shared demo match. They are covered by the widget tests against the fake API and by the existing API
tests for the ladder, close, report and block.

## Demo script

**Before you start:** the local stack must be running, rebuilt with this change. Sign in as Lakshmi, `9000000001`,
code `123456`. She is matched with Ravi and has a short chat.

1. Open **Chats**. Ravi's row shows the newest message, its time and, if Ravi wrote last, the unread count.
2. Tap the row. The screen shows Ravi's blurred photo, his card, and what he shares, with **Chat** pinned at the
   bottom.
3. Scroll to **What you share with each other**. Each step says what it shows and where it stands.
4. On **Clear photo**, tap **Share** (or **Agree** if Ravi asked). It says you are waiting for him.
5. Sign in as Ravi (`9000000002`) in another session or later, and agree. Back as Lakshmi, the photo is clear.
6. Tap **Stop sharing** on Clear photo. The dialog says Ravi won't see it and later steps close too. Tap Cancel.
7. Tap **End this match**. Read what happens, then tap Cancel.
8. Switch to Telugu and set the phone's text to its largest: nothing is cut off.
