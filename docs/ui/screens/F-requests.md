# F · Requests

**Covers:**
- the **Requests** tab: every interest and number request you received or sent;
- each request's status in a pill (Sent, Seen, Accepted, Declined, Expired, Withdrawn) and its history with
  dates: sent, seen, answered, and until when an open one stays open;
- answering a received request: say yes, or say no after a short confirmation;
- the loading, error, empty and "more to show" states.

All screens use the design system (`lib/ui/`). Requests show the first letter of the name, not a photo, so the tab
needs no secure flag (the same rule as Chats, E-2). Telugu copy needs native review
(`apps/mobile/lib/l10n/glossary.md`).

## Flow

```text
Requests ─┬─ Received ─ card ─┬─ Yes (accept) ─ line "You both said yes" ─ Open chat ─ Match
          │                   └─ No, thank you ─ asks first ─ Declined
          └─ Sent ───── card (status and history only)
From Updates: a request notification opens the same screen, with Back.
```

## Behaviour and API changes in this slice

**No API change.** `GET /v1/requests` already returns the kind, status, `sentAt`, `seenAt`, `respondedAt`,
`expiresAt`, `matchId` and paging.

| # | Change | Why |
| --- | --- | --- |
| F-1 | **Each request is a card**: first letter, name, what it is in words ("Is interested in you", "Asks to share family name and phone number", "You showed interest", …), a `StatusPill`, and the history with dates. | Brief: status pills and history; rule "requests you can see" |
| F-2 | **Dates read naturally** ("Today, 10:05", "Yesterday, 18:30", "1 Dec, 10:00"), in the member's language. Before, they were built by hand as `1/12/2026 10:00`. | Audit 5 |
| F-3 | **An open request shows "Open until {date}"**, from `expiresAt`. A plain date, not a countdown. | Rule "requests you can see"; principle 1 (no countdown pressure) |
| F-4 | **Answer buttons say what they do**: "Yes, I'm interested too" for interest, "Agree to share" for a number request, then "No, thank you". Before: Accept (filled) and Decline (outlined) on every card. Now one secondary button and one text action per card, so the screen has no competing filled buttons. | Principle 4; audit 3 (several primary buttons) |
| F-5 | **Saying no asks first**: who sees what, and that it can't be undone. For a number request it also says your family name and phone stay private and the match stays open (the server clears that step's offer). Before, one tap declined. | Dignity and control, as in E-5 and E-6 |
| F-6 | **After answering, a line says what happened**: "You both said yes. You can chat with {name} now." with **Open chat**; "You now see each other's family name and phone number."; "You said no to {name}.". An accepted request with a match keeps an **Open chat** action. | Rule "reasons, not silence" |
| F-7 | **If it was already answered** (the server says `invalid_state`, for example it expired a moment ago), the line says so and the list reloads, instead of an unhandled error. | Audit 6 |
| F-8 | **Received and Sent** use a design-system `SegmentTabs` instead of Material's `SegmentedButton`, with 48dp targets and "selected" read out. | Design system only |
| F-9 | **States:** loading skeleton; error with Try again (before, an error left the spinner forever); an empty state for each tab that says what will appear, with **See suggestions**; **Show more** when there is another page. Before, only the first 25 were shown. | Audit 6; "every list is paginated" |
| F-10 | **From a notification,** the screen has a Back button. Before, the pushed copy had none. | Audit 2 (navigation) |

## Screens

### F1 Requests

**Layout:**
- top bar: Updates and the language button (on the tab), or Back (from a notification);
- heading "Requests", and the line "Interest and number requests, and where each one stands.";
- `SegmentTabs`: **Received** (`tab-received`) and **Sent** (`tab-sent`);
- a notice line after an answer (`requests-notice`);
- one `RequestCard` per request (`request-<id>`):
  - a circle with the first letter of the name;
  - the name, and what the request is, in words;
  - the `StatusPill` (`status-<id>`);
  - history: "Sent {when}", "Seen {when}", "Answered {when}", and "Open until {date}" while it is open;
  - received and open: **Yes, I'm interested too** or **Agree to share** (`accept-<id>`, secondary button) and
    **No, thank you** (`decline-<id>`, text action);
  - accepted with a match: **Open chat** (`open-match-<id>`);
- **Show more** (`requests-more`) when there are more.

**States:**
- loading: a skeleton list;
- error: `ErrorState` with Try again;
- empty, received (`requests-empty`): "No requests yet · When someone is interested in you, or asks to share
  numbers, it shows here.", with **See suggestions**;
- empty, sent: "You haven't sent any yet · When you tap Interested on a suggestion, you can follow it here.",
  with **See suggestions**.

| Text | English | Telugu |
| --- | --- | --- |
| Line | Interest and number requests, and where each one stands. | ఆసక్తి, నంబర్ అభ్యర్థనలు, ఒక్కొక్కటి ఎక్కడ ఉందో. |
| Interest, received | Is interested in you | మీపై ఆసక్తి చూపారు |
| Interest, sent | You showed interest | మీరు ఆసక్తి చూపారు |
| Number, received | Asks to share family name and phone number | ఇంటి పేరు, ఫోన్ నంబర్ పంచుకోవాలని అడుగుతున్నారు |
| Number, sent | You asked to share family name and phone number | ఇంటి పేరు, ఫోన్ నంబర్ పంచుకోవాలని మీరు అడిగారు |
| Open until | Open until {date} | {date} వరకు తెరిచి ఉంటుంది |
| Today | Today | ఈ రోజు |
| Yes, interest | Yes, I'm interested too | అవును, నాకు కూడా ఆసక్తి ఉంది |
| Yes, number | Agree to share | పంచుకోవడానికి ఒప్పుకోండి |
| No | No, thank you | వద్దు, ధన్యవాదాలు |
| No, title | Say no to {name}? | {name}కు వద్దు అని చెప్పాలా? |
| No, interest | {name} will see that you said no. This can't be undone. | మీరు వద్దన్నారని {name} చూస్తారు. దీన్ని వెనక్కి తీసుకోలేరు. |
| No, number | {name} will see that you said no. Your family name and phone stay private, and your match stays open. | మీరు వద్దన్నారని {name} చూస్తారు. మీ ఇంటి పేరు, ఫోన్ గోప్యంగానే ఉంటాయి, మీ సంబంధం కొనసాగుతుంది. |
| No, button | Say no | వద్దు అని చెప్పండి |
| After yes, interest | You both said yes. You can chat with {name} now. | మీరిద్దరూ అవును అన్నారు. ఇప్పుడు {name}తో చాట్ చేయవచ్చు. |
| After yes, number | You now see each other's family name and phone number. | ఇప్పుడు మీరు ఒకరి ఇంటి పేరు, ఫోన్ నంబర్ ఒకరు చూస్తారు. |
| After no | You said no to {name}. | మీరు {name}కు వద్దు అని చెప్పారు. |
| Already answered | This request was already answered, or has expired. | ఈ అభ్యర్థనకు ఇప్పటికే జవాబు ఇచ్చారు, లేదా గడువు ముగిసింది. |
| Empty, received | No requests yet · When someone is interested in you, or asks to share numbers, it shows here. | ఇంకా అభ్యర్థనలు లేవు · ఎవరైనా మీపై ఆసక్తి చూపినా, నంబర్లు పంచుకోవాలని అడిగినా, ఇక్కడ కనిపిస్తుంది. |
| Empty, sent | You haven't sent any yet · When you tap Interested on a suggestion, you can follow it here. | మీరు ఇంకా ఏదీ పంపలేదు · సూచనలో "ఆసక్తి ఉంది" నొక్కితే, అది ఇక్కడ చూడవచ్చు. |
| More | Show more | మరిన్ని చూపించు |

## Shared pieces (design system)

- **`SegmentTabs`:** two to four labelled choices in one row, one selected. 48dp tall, wraps its labels at 200%
  text, and reads as "Received, selected, button".
- **`RequestCard`:** one request: initial, name, what it is, a status pill, history lines, and an action slot. The
  name, what it is, the status and the history read as one item; the actions are separate buttons.
- `InitialAvatar`: the first-letter circle, now shared by `ChatRow` and `RequestCard`.

## Accessibility

- Each card reads "Ravi, Asks to share family name and phone number, Seen, Sent 1 Dec, 10:00, Seen 1 Dec, 11:00,
  Open until 15 Dec", then its buttons.
- The status is a pill with an icon and a word, never colour alone.
- The tabs say which one is selected. The notice after an answer is a live region.
- Saying no confirms in a dialog that lists the consequence and puts the button in red.

## Tests

- **`test/matching_test.dart`:** the existing requests test, updated for the new wording ("Ravi", "Asks to share
  family name and phone number" instead of "Number request · Ravi").
- **`test/requests_test.dart`** (new):
  - received and sent, each with its pill and history;
  - "Open until" only while open;
  - accepting interest shows the line and Open chat;
  - No, thank you asks first, Cancel keeps it, Say no declines;
  - already answered (409) shows the line and reloads;
  - the empty states and See suggestions;
  - the error state's Try again;
  - Show more loads page 2;
  - from a notification, Back returns.
- **`test/ui/screens/f_requests_golden_test.dart`:** every screen and state, in English and Telugu, at 100% and
  200% text.
- **`test/ui/screens/f_requests_a11y_test.dart`:** the same screens against the tap-target, label and contrast
  guidelines.

## Screenshots

- `F/screens-en-100.jpg` and `F/screens-te-200.jpg`: the goldens, rendered with the app's real fonts.
- `F/emulator.jpg`: the emulator against the local API: Received and Sent in English, and Received in Telugu.
  Requests show no photos, so these are real screenshots.

**Checked on the emulator against the local API**, as Lakshmi (`9000000001`), by reading the accessibility tree:
- each card reads as one item, for example "Ravi, Is interested in you, Accepted, Sent Yesterday, 3:32 PM, Seen
  Yesterday, 4:02 PM, Answered Yesterday, 4:02 PM", then **Open chat** as its own button;
- Received is reported as selected. Sent shows "You showed interest" with each status and nothing to answer;
- **Open chat** opens the match (Back returns);
- in Telugu, dates read "ఈ రోజు, 9:01", and the pill reads "అంగీకరించారు".

**Found and fixed during the check:**
- in Telugu at 200%, a long status ("ఉపసంహరించారు", Withdrawn) broke mid-word inside its pill, next to the letter
  circle. The pill and history now use the card's full width;
- a withdrawn request said "Answered". The answered line now shows only for Accepted and Declined.

**Not done on the emulator:** answering. The demo data has no open request for Lakshmi, and making one would change
the shared demo data. Accepting, saying no (with its confirmation), the already-answered case and Show more are
covered by `test/requests_test.dart` against the fake API, and by the existing API tests for accept and decline.

## Demo script

**Before you start:** the local stack must be running. Sign in as Lakshmi, `9000000001`, code `123456`.

1. Open **Requests**. **Received** is selected. Each card shows a name, what the request is, a status pill and its
   history with dates.
2. Find a request that is still open: it says "Open until …" and has two answers.
3. Tap **No, thank you**. Read what happens, then tap **Cancel**. Nothing changed.
4. Tap **Sent**. Each request you sent shows where it stands. Nothing here can be answered.
5. On an accepted request, tap **Open chat**: the match opens.
6. Open **Updates** and tap a request notification, if there is one. Requests opens with **Back**.
7. Switch to Telugu and set the phone's text to its largest: nothing is cut off, and the tabs still fit.
