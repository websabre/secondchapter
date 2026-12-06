# J · Support and safety

**Covers:**
- Help and support: your requests for help, each with its ticket number, status and reply time;
- asking for help: one task per screen, then a page with the ticket number and when we reply;
- a request for help as a conversation, with a reply box while it is open;
- safety tips, with the official helplines;
- the report sheet: what happened, a note, block, then a confirmation that says where the outcome will appear;
- My reports: each report's status, its outcome in words, and a way to ask support about it.

All screens use the design system (`lib/ui/`). Telugu copy needs native review (`apps/mobile/lib/l10n/glossary.md`).

## Flow

```text
Me ─┬─ Help and support ─┬─ Ask for help ─ topic ─ message ─ Send ─ "We have your message" (number, reply time) ─ Done
    │                    ├─ a request ─ conversation ─ reply (while open)
    │                    └─ Safety tips
    └─ My reports ─ status · outcome ─ Ask support about this ─ Ask for help (topic: Safety)

Profile, card or chat ─ Report ─ what happened ─ note ─ also block ─ Send ─ "Thank you" (outcome in My reports) ─ Done
```

## Behaviour and API changes in this slice

**No API change. No new dependency.**

| # | Change | Why |
| --- | --- | --- |
| J-1 | **Help and support** opens on your requests for help. **Ask for help** is a button that opens its own screen. Before: the form and the list on one screen. | One task per screen |
| J-2 | **Each request** is a card: topic, ticket number, a status pill (Waiting for us, Answered, Closed), "Asked on …", and "We reply by …" while it waits. A late request says "We're late replying. It has been passed to the person in charge of support." | Rule "support that answers"; spec: unanswered tickets escalate to a named owner |
| J-3 | **Asking for help:** the topic is a list of large choices, not a dropdown. Nothing is chosen at first; Send asks for a topic and a few words if either is missing. Before: "My account" was preselected, and an empty message was sent to the server. | One task per screen; no wasted round trip |
| J-4 | **After sending:** a page "We have your message" with the ticket number in large type and "We reply within 24 hours, by {day and time}". **Done** returns to the list, where the new request is at the top. Before: one line under the form. | Rule "support that answers" |
| J-5 | **A request** reads as a conversation (`ChatBubble`), with "You" and "Second Chapter team". The reply box (`ChatComposer`) shows while it is open. A closed request says so and offers Ask for help. | Design system |
| J-6 | **Safety tips** (new screen, from Help and support): five plain tips, then "If you are in danger" with 112 and the cyber crime helpline 1930. Each number stays visible as text with its purpose, and has a **Call 112** / **Call 1930** button that opens the phone app with the number filled in; the member presses call (owner decision J-Q2). | Brief |
| J-7 | **Report sheet:** the design-system sheet with large reason choices (nothing chosen at first), a note, and "Also block this person" as a switch (on, as before). Send asks for a reason if none is chosen. Before: "Something else" was preselected. | Honest reports |
| J-8 | **After reporting:** the sheet says "Thank you. We'll tell you what we did within 24 hours. You'll find it under My reports." with **Done**. Before: a short snackbar that disappeared. | Brief: the report flow shows the outcome |
| J-9 | **A failed report or ticket** shows the error and keeps what was written. Before: nothing happened on screen. | Bug |
| J-10 | **My reports:** each report is a card: reason, a status pill (Checking, Decided), "Reported on …", then either "We'll answer by …" or the outcome in words with "Decided on …". A decided report has **Ask support about this**, which opens Ask for help with Safety chosen. | Rule "reasons, not silence"; appeal path |
| J-11 | **Loading, error and empty** states on all three lists. Before: a spinner that never stopped on failure. | Design system |
| J-12 | **Who was reported** (owner decision J-Q1): each report card is titled with the reported member's first name (`reportedFirstName`, API commit 19ed8f7), with the reason and date under it. When they have asked to delete their account, it says "A member who has left". | Owner decision |

## Screens

### J1 Help and support

- heading "Help and support", the line "A person reads every message. We tell you when we'll reply.";
- **Your requests for help:** cards (`ticket-<id>`), newest first. Empty: "You haven't asked for help yet.";
- rows: **Safety tips** (`open-safety-tips`), **My reports** (`open-my-reports-from-support`);
- pinned: **Ask for help** (`ticket-new`).

### J2 Ask for help

- heading "Ask for help", the line "Choose a topic and tell us what happened. A person replies.";
- **Topic:** `OptionList` (`topic-<code>`): My account, Verification, Matches, Safety, Payments, Something else;
- **How can we help?** (`ticket-message`), up to 2000 characters;
- pinned: **Send** (`ticket-send`).

### J3 We have your message

- heading "We have your message";
- the ticket number in large type, "Ticket SC-001041. We reply within 24 hours." (`ticket-promise`), and "by {day and
  time}";
- pinned: **Done** (`ticket-done`).

### J4 A request for help

- heading: the ticket number; under it the topic and the status pill;
- the conversation; then the box and **Send** (`ticket-reply`, `ticket-reply-send`) while it is open, or "This
  request is closed. If you need more help, ask again." with **Ask for help**.

### J5 Safety tips

- heading "Staying safe";
- tips (`IconLine`):
  - "Meet in a public place the first few times, and tell family or a friend where you are going.";
  - "Never send money, gift cards or bank details, whatever the reason.";
  - "Keep chatting here until you have both agreed to share numbers.";
  - "Be careful with talk of investments, trading or a sudden emergency. Report it.";
  - "If something feels wrong, you can report or block from any profile or chat.";
- **If you are in danger:** "The buttons open your phone app with the number filled in. You press call." Then each
  helpline as text (`helpline-112`, `helpline-1930`) with its button under it (`call-112`, `call-1930`):
  "Call 112 for police, ambulance or fire." · "Lost money online? Call 1930, the national cyber crime helpline, or
  report it at cybercrime.gov.in.";
- the buttons never place a call. They open the dialler (`tel:` link, `PhoneDialer` in `lib/services/dialer.dart`).
  When no phone app can open it, the number is copied and a banner says so (`dialer-fallback`, read aloud). If even
  copying fails, the number is still on screen as text.

### J6 Report

- sheet title "What happened?";
- reasons (`reason-<code>`), the note (`report-note`), **Also block this person** (`report-block`), **Send report**
  (`report-send`);
- after sending: "Report sent", the line above, and **Done** (`report-done`).

### J7 My reports

- heading "My reports", the line "We tell you what we did within 24 hours.";
- cards (`report-<id>`), with the outcome or due time (`report-outcome-<id>`) and **Ask support about this**
  (`report-ask-<id>`). Empty: "You haven't reported anyone."

| Text | English | Telugu |
| --- | --- | --- |
| Support line | A person reads every message. We tell you when we'll reply. | ప్రతి సందేశాన్ని ఒక వ్యక్తి చదువుతారు. ఎప్పుడు జవాబు ఇస్తామో చెబుతాం. |
| Section | Your requests for help | మీ సహాయ అభ్యర్థనలు |
| Empty | You haven't asked for help yet. | మీరు ఇంకా సహాయం అడగలేదు. |
| Asked | Asked on {when} | {when}న అడిగారు |
| Due | We reply by {when} | {when} లోపు జవాబు ఇస్తాం |
| Late | We're late replying. It has been passed to the person in charge of support. | జవాబు ఆలస్యమైంది. సహాయ బాధ్యులకు అప్పగించాం. |
| Ask line | Choose a topic and tell us what happened. A person replies. | విషయం ఎంచుకుని, ఏం జరిగిందో చెప్పండి. ఒక వ్యక్తి జవాబు ఇస్తారు. |
| Need topic | Choose a topic. | ఒక విషయం ఎంచుకోండి. |
| Need words | Write a few words so we can help. | సహాయం చేయడానికి కొన్ని మాటలు రాయండి. |
| Sent title | We have your message | మీ సందేశం మాకు అందింది |
| By | by {when} | {when} లోపు |
| Done | Done | సరే |
| Closed | This request is closed. If you need more help, ask again. | ఈ అభ్యర్థన ముగిసింది. ఇంకా సహాయం కావాలంటే మళ్లీ అడగండి. |
| Tips title | Staying safe | సురక్షితంగా ఉండండి |
| Tip 1 | Meet in a public place the first few times, and tell family or a friend where you are going. | మొదటి కొన్నిసార్లు బహిరంగ ప్రదేశంలో కలవండి, ఎక్కడికి వెళ్తున్నారో కుటుంబానికి లేదా స్నేహితులకు చెప్పండి. |
| Tip 2 | Never send money, gift cards or bank details, whatever the reason. | కారణం ఏదైనా, డబ్బు, గిఫ్ట్ కార్డ్‌లు లేదా బ్యాంక్ వివరాలు ఎప్పుడూ పంపకండి. |
| Tip 3 | Keep chatting here until you have both agreed to share numbers. | మీరిద్దరూ నంబర్లు పంచుకోవడానికి ఒప్పుకునే వరకు ఇక్కడే మాట్లాడండి. |
| Tip 4 | Be careful with talk of investments, trading or a sudden emergency. Report it. | పెట్టుబడులు, ట్రేడింగ్ లేదా అకస్మాత్తు అత్యవసరం గురించి మాటలతో జాగ్రత్త. ఫిర్యాదు చేయండి. |
| Tip 5 | If something feels wrong, you can report or block from any profile or chat. | ఏదైనా సరిగ్గా లేదనిపిస్తే, ఏ ప్రొఫైల్ లేదా చాట్ నుండైనా ఫిర్యాదు లేదా బ్లాక్ చేయవచ్చు. |
| Danger | If you are in danger | మీరు ప్రమాదంలో ఉంటే |
| 112 | Call 112 for police, ambulance or fire. | పోలీసు, అంబులెన్స్ లేదా అగ్నిమాపక సేవల కోసం 112కు కాల్ చేయండి. |
| 1930 | Lost money online? Call 1930, the national cyber crime helpline, or report it at cybercrime.gov.in. | ఆన్‌లైన్‌లో డబ్బు పోయిందా? జాతీయ సైబర్ క్రైమ్ హెల్ప్‌లైన్ 1930కు కాల్ చేయండి, లేదా cybercrime.gov.inలో ఫిర్యాదు చేయండి. |
| Call button | Call {number} | {number}కు కాల్ చేయండి |
| Dial hint | The buttons open your phone app with the number filled in. You press call. | బటన్‌లు మీ ఫోన్ యాప్‌ను నంబర్‌తో సహా తెరుస్తాయి. కాల్ మీరే నొక్కాలి. |
| No dialler | This phone can't open a phone app. We copied {number}, so you can paste it where you make calls. | ఈ ఫోన్‌లో కాల్ చేసే యాప్ తెరవలేకపోయాం. {number} కాపీ చేశాం, కాల్ చేసే చోట అతికించండి. |
| Need reason | Choose what happened. | ఏం జరిగిందో ఎంచుకోండి. |
| Report sent | Report sent | ఫిర్యాదు పంపబడింది |
| Report line | Thank you. We'll tell you what we did within 24 hours. You'll find it under My reports. | ధన్యవాదాలు. 24 గంటల్లో మేం ఏం చేశామో చెబుతాం. అది "నా ఫిర్యాదులు"లో కనిపిస్తుంది. |
| Reports line | We tell you what we did within 24 hours. | 24 గంటల్లో మేం ఏం చేశామో చెబుతాం. |
| Reported | Reported on {when} | {when}న ఫిర్యాదు చేశారు |
| Due | We'll answer by {when} | {when} లోపు జవాబు ఇస్తాం |
| Decided | Decided on {when} | {when}న నిర్ణయించాం |
| Ask | Ask support about this | దీని గురించి సహాయ బృందాన్ని అడగండి |
| Empty | You haven't reported anyone. | మీరు ఎవరిపైనా ఫిర్యాదు చేయలేదు. |
| Pills | Checking · Decided | పరిశీలిస్తున్నాం · నిర్ణయించాం |
| Left | A member who has left | వెళ్లిపోయిన ఒక సభ్యులు |

**The helplines are official numbers:** 112 is India's Emergency Response Support System (112.gov.in), and 1930 is the
National Cyber Crime Helpline (cybercrime.gov.in). Check them again before each release.

## Shared pieces (design system)

- **`CaseCard`** (new, `components/support.dart`): one support request or one report. A title and a subtitle, a
  `CaseStatus` pill, history lines, and an action slot. It reads as one item, and is a button when it opens
  something.
- **`CaseStatus`**: waiting, answered, closed (requests for help); checking, decided (reports). Each has its own icon
  and colour, and is never colour alone.

## Accessibility

- Cards read as one item: "Verification, ticket SC-001041, Waiting for us, Asked on …, We reply by …, button".
- Errors such as "Choose a topic" are announced, and they sit next to the field they are about.
- The confirmation pages put their heading in focus first.
- The helplines are written in digits, so screen readers read them as numbers.

## Tests

- **Existing, updated where the flow gained a step:**
  - `messaging_test.dart`: support goes Ask for help, topic, message, Send, then Done; the report test taps Done;
  - `discovery_test.dart`: reports choose a reason and tap Done;
  - `chat_test.dart` is unchanged.
- **`test/support_test.dart`** (new):
  - Send asks for a topic and a message;
  - the confirmation page shows the number and the reply time;
  - a request card shows its status, and the late line when escalated;
  - a closed request has no reply box;
  - a reply appears in the conversation;
  - safety tips show both helplines;
  - each Call button hands its number to the dialler (J-Q2);
  - with no phone app, the number is copied and the member is told (J-Q2);
  - a report needs a reason, keeps the sheet open on failure, and shows "Report sent" before Done;
  - My reports shows the due time or the outcome, and Ask support opens with Safety chosen;
  - load failures offer Try again.
- **`test/ui/screens/j_support_golden_test.dart`** and **`j_support_a11y_test.dart`:** every screen and state, in
  English and Telugu, at 100% and 200% text.

## Questions for the owner

- **J-Q1, decided 2026-12-06:** show the reported member's first name, only to the reporter, and "A member who has
  left" once they have asked to delete their account (J-12).
- **J-Q3, open:** reports are deleted when the reported member's deletion completes (`docs/open-questions.md`).
- **J-Q2, decided 2026-12-06:** add `url_launcher` (BSD-3-Clause, from the Flutter team). 112 and 1930 get buttons
  that open the dialler with the number filled in, and never call by themselves. The numbers stay visible as text.
  The Android manifest declares the `tel` intents (package visibility), and the number is copied when there is no
  dialler.

## Screenshots

- `J/screens-en-100.jpg` and `J/screens-te-200.jpg`: the 18 goldens in order:
  - J1: empty, three requests, further down, load error;
  - J2: Ask for help, and its checks;
  - J3: the confirmation;
  - J4: answered, late, closed;
  - J5: the tips, the helplines with their Call buttons, and the copied-number banner;
  - J6: the report sheet, its check, and "Report sent";
  - J7: My reports, and empty.

**Checked on the emulator against the local API**, as Lakshmi (`9000000001`), by reading the accessibility tree.
Nothing was sent:
- Help and support: the line, "You haven't asked for help yet.", Staying safe, My reports, and Ask for help;
- Ask for help, then Send at once: "Choose a topic." and "Write a few words so we can help.";
- Staying safe: the five tips, then "If you are in danger" with 112 and 1930;
- Call 112 opened the Google phone app with 112 filled in, and no call was placed (screenshot checked, `dumpsys
  telecom` showed no call). Back returned to Staying safe;
- My reports: "You haven't reported anyone.";
- from a suggestion, Report: the seven reasons (none chosen) and "Also block this person". Send report said "Choose
  what happened." and sent nothing; Back closed the sheet.

**Found and fixed while checking:** in the accessibility checks, each request card's tap area was a separate node
with no words. The card and its summary are now one node.

**Not done on the emulator:**
- sending a request for help, a reply or a report, which would change the shared demo data;
- the late and closed states.

`support_test.dart`, `messaging_test.dart` and `discovery_test.dart` cover them against the fake API.

**For the native reviewer:**
- at 200%, "cybercrime.gov.in" wraps inside the domain name;
- the slice G string `reportPerson` uses "రిపోర్ట్", while the rest of the app uses "ఫిర్యాదు".

## Demo script

**Before you start:** the local stack must be running. Sign in as Lakshmi, `9000000001`, code `123456`.

1. Open **Me**, then **Help and support**. Your requests are listed, each with its number and status.
2. Tap **Ask for help**, then **Send** at once: it asks for a topic and a few words. Choose **Verification**, write a
   line, and tap **Send**.
3. Read the ticket number and when we reply. Tap **Done**: the new request is at the top.
4. Open it. Your message is in the conversation; write a reply and send it.
5. Back on Help and support, tap **Safety tips**. Read the tips and the two helplines.
6. Open **Me**, then **My reports**. Each report says what we did, or when we'll answer.
7. Open a suggestion, tap **Report**, then **Send report** without a reason: it asks for one. Close the sheet
   without sending.
8. Switch to Telugu and set the phone's text to its largest: nothing is cut off.
