# G · Chat

**Covers:**
- the conversation with one match (the Chats list is slice E): messages by day, each with its time, and Sending,
  Sent, Seen or "Not sent. Tap to try again";
- gentle banners: the early-chat safety tip, a warning on a message that mentions money or investments, and the
  reason when a message of yours is not sent;
- report and block from the chat;
- loading, error, empty, earlier messages and the ended state.

All screens use the design system (`lib/ui/`). Chat is always free; nothing here mentions a plan. Telugu copy needs
native review (`apps/mobile/lib/l10n/glossary.md`).

**Secure flag:** the chat shows no photos; the top bar shows the first letter of the name. It opens on top of the
match screen, whose secure flag covers the whole window, so the chat is protected from screenshots too (checked on
the emulator: its screenshots are black). Nothing in the chat depends on that.

## Flow

```text
Match ─ Chat ─┬─ write ─ Send ─ Sending… ─ Sent ─ Seen
              │                 └─ offline: Not sent. Tap to try again (same message, sent once)
              │                 └─ not allowed: the reason, and your text back in the box
              ├─ Show earlier messages
              └─ Report or block ─ sheet ─┬─ Report (the existing report sheet)
                                          └─ Block (asks first) ─ back to Chats
```

## Behaviour and API changes in this slice

**No API change.** `GET /v1/matches/{id}/messages` already pages with `before`, and `POST` is idempotent on
`clientKey`.

| # | Change | Why |
| --- | --- | --- |
| G-1 | **Your message appears at once** as "Sending…", then Sent, then Seen. Before, it appeared only after the server answered. | Brief: offline queue indicator; audit 6 |
| G-2 | **If it can't be sent (offline or a server error), it stays in the conversation** as "Not sent. Tap to try again". Tapping sends the same message again with the same `clientKey`, so it can never arrive twice. Before, an error line appeared and the message was lost from view. | Checkpoint 1, decision 4 |
| G-3 | **A message that isn't allowed** (money, UPI or bank details, handles before step 3) shows its reason in a warning banner above the box, and your text goes back into the box so you can change it. Before: a red line. | Brief: gentle banners; rule "reasons, not silence" |
| G-4 | **A received message that mentions money or investments** carries a warning banner above it, with **Report** right there. Before: a red "Be careful" line inside the bubble. | Brief: gentle banners; rule "report and block everywhere" |
| G-5 | **The early-chat safety tip** is a design-system info banner at the start of the conversation. | Design system |
| G-6 | **Report or block** is a labelled button in the top bar. It opens a sheet with **Report** (the existing report sheet) and **Block** (asks first, as on the match screen). After blocking, you return to Chats. Before, the chat had neither. | Rule "report and block everywhere" |
| G-7 | **Messages are grouped by day** ("Today", "Yesterday", "1 Dec"), and each shows its time. | Audit 5 |
| G-8 | **Show earlier messages** loads the next 50. Before, only the newest 50 were shown. | "every list is paginated" |
| G-9 | **States:** loading skeleton; error with Try again; empty "Say hello. Chat is always free."; if the match has ended (the server says `invalid_state`), the box is replaced by "This match has ended · The chat is closed." | Audit 6 |
| G-10 | **The box and Send** are design-system pieces. Send has a word and an icon. At large text sizes, Send moves under the box instead of squeezing it. | Principle 5; text at 200% |

## Screens

### G1 Chat

**Layout:**
- top bar: Back; the first letter and the name; **Report or block** (`chat-safety`). No language button: it is on
  the match screen one step back, and at 200% text it pushed the top bar to three lines;
- the conversation, newest at the bottom:
  - at the start, in early chat (before step 3), the safety tip (`safety-tip`, info banner);
  - **Show earlier messages** (`chat-earlier`) when there are more;
  - a day line before each day's first message;
  - `ChatBubble`s: theirs on the left, yours on the right, with the time and delivery state;
  - above a flagged message of theirs: a warning banner (`warning-<id>`) with **Report**;
- at the bottom of the conversation, just above the box, after a message is refused: a warning banner
  (`chat-notice`) with the reason. It is inside the conversation, so at 200% text it scrolls instead of squeezing
  the screen;
- the box (`chat-input`, "Write a message") and **Send** (`chat-send`).

**States:**
- loading: a skeleton list;
- error: `ErrorState` with Try again;
- empty: "Say hello. Chat is always free." with the safety tip when early;
- ended: the note instead of the box.

### G2 Report or block (sheet)

- title "Keep yourself safe";
- line "If something feels wrong, tell us. We look at every report, and you'll see what we decided in My reports.";
- **Report {name}** (`chat-report`), secondary, opens the existing report sheet;
- **Block {name}** (`chat-block`), destructive text action, asks first with the existing Block dialog (`block-yes`).

| Text | English | Telugu |
| --- | --- | --- |
| Top bar button | Report or block | రిపోర్ట్ లేదా బ్లాక్ |
| Sheet title | Keep yourself safe | మిమ్మల్ని మీరు జాగ్రత్తగా ఉంచుకోండి |
| Sheet line | If something feels wrong, tell us. We look at every report, and you'll see what we decided in My reports. | ఏదైనా సరిగా లేదనిపిస్తే మాకు చెప్పండి. ప్రతి రిపోర్ట్‌ను మేము చూస్తాం, మేము ఏం నిర్ణయించామో "నా రిపోర్ట్‌లు"లో చూడవచ్చు. |
| Report | Report {name} | {name}ను రిపోర్ట్ చేయండి |
| Block | Block {name} | {name}ను బ్లాక్ చేయండి |
| Earlier | Show earlier messages | ముందరి సందేశాలు చూపించు |
| Warning on theirs | This message mentions money or investments. Never send money to someone you met here. | ఈ సందేశంలో డబ్బు లేదా పెట్టుబడుల ప్రస్తావన ఉంది. ఇక్కడ కలిసిన వారికి ఎప్పుడూ డబ్బు పంపకండి. |
| Refused, then | Your message is still in the box, so you can change it. | మీ సందేశం ఇంకా బాక్స్‌లోనే ఉంది, మీరు మార్చుకోవచ్చు. |
| Ended | This match has ended · The chat is closed. | (existing) |

The refusal reasons (`blocked_*`), the safety tip, Sending, Sent, Seen and "Not sent. Tap to try again" are
existing strings.

## Shared pieces (design system)

- **`ChatComposer`:** the message box and a labelled **Send** button. Send is busy while sending; with an empty box
  it does nothing (it is never greyed out). At text scale 1.5 and above, Send sits under the box.
- **`DayDivider`:** a centred day line in the conversation, read as a heading.

## Accessibility

- Each message reads its text, then the time and Sent or Seen. A failed one is a button: "Not sent. Tap to try
  again".
- The warning banner on a message is read before the message, and its Report is a separate button.
- The refusal banner is a live region, so TalkBack announces it after Send.
- Report or block is a word, not an icon. Block asks first, with its consequence.

## Tests

- **`test/messaging_test.dart`:** the existing chat tests, kept (keys unchanged).
- **`test/chat_test.dart`** (new):
  - your message shows Sending… then Sent;
  - offline: "Not sent. Tap to try again", and the retry uses the same `clientKey`;
  - a refused message shows the reason and puts the text back in the box;
  - a flagged message has a warning with Report;
  - days and times;
  - Show earlier messages asks for `before`;
  - Report or block: Report opens the report sheet; Block asks first and returns to Chats;
  - empty, error and ended states.
- **`test/ui/screens/g_chat_golden_test.dart`** and **`g_chat_a11y_test.dart`:** every state, in English and
  Telugu, at 100% and 200% text.

## Screenshots

- `G/screens-en-100.jpg` and `G/screens-te-200.jpg`: the goldens, rendered with the app's real fonts.
- No emulator sheet: the chat opens over the match screen's secure flag, so Android captures it as black.

**Checked on the emulator against the local API**, as Lakshmi (`9000000001`) in her chat with Ravi, by reading the
accessibility tree:
- the safety tip, the day line "Yesterday", each message with its time, and "Sent" on hers;
- "my upi is lakshmi@okaxis": the server refused it, the banner read "Not sent: please don't share UPI or bank
  details. Your message is still in the box, so you can change it.", and the box held the text again;
- in airplane mode, "Are you free on Sunday?" appeared under "Today" as "Not sent. Tap to try again". It was
  not retried, so nothing reached the demo data;
- **Report or block** opened the sheet: "Keep yourself safe", the line, Report Ravi and Block Ravi. Closed without
  choosing.

**Found and fixed while checking:**
- at 200% text, the refusal banner, the box and the top bar left no room on the phone. The banner now sits inside the
  conversation, just above the box;
- in Telugu at 200%, the top bar took three lines. The language button left the chat (it is on the match screen);
- goldens show times in local time, so CI now runs `flutter test` in India time (`TZ=Asia/Kolkata`). Without
  it, the E, F and G goldens fail on a UTC runner.

**Not done on the emulator:** a successful send, the retry, Report and Block. Each would change the shared demo
chat. `test/chat_test.dart` covers them against the fake API, and the existing API tests cover idempotent sends,
report and block.

**Known limit:** a message that was not sent lives only on the screen. Leaving the chat drops it (decision 4 chose
"Tap to try again" over an outbox). The text is never sent twice, but it isn't kept either.

## Demo script

**Before you start:** the local stack must be running. Sign in as Lakshmi, `9000000001`, code `123456`.

1. Open **Chats**, then Ravi, then **Chat**. Messages are grouped by day, each with its time. The safety tip sits
   at the start.
2. Write "Namaste" and tap **Send**. It shows Sending…, then Sent.
3. Write "my upi is lakshmi@okaxis" and tap **Send**. A banner says why it wasn't sent, and your text is back in the
   box. Clear it.
4. Turn on airplane mode. Send "Are you free on Sunday?". It says "Not sent. Tap to try again". Turn airplane mode
   off and tap it: it sends once.
5. Tap **Report or block**. Read the sheet, then close it without choosing.
6. Switch to Telugu and set the phone's text to its largest: Send moves under the box and nothing is cut off.
