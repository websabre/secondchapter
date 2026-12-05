# B · Clear-to-Match

**Covers:**
- why we check, and the deletion promise;
- verification consent;
- choosing a status;
- the photo check (ID and selfie), including the failed check and the request for a person to check instead;
- the document: tips, preview and taking it again;
- sending for review;
- in review;
- approved, with the badge;
- rejected, with the reason;
- the appeal;
- a request for more information, and a removed badge.

All screens use the design system (`lib/ui/`) and the `StepPage` layout from slice A. The whole flow runs under
Android's secure flag, so it can't be screenshotted or shown in the recent-apps preview. Telugu copy needs native
review (`apps/mobile/lib/l10n/glossary.md`).

## Flow

The server decides which screen shows, from `GET /v1/verification`. Members can leave at any point and come back
to the same place. Screens marked *local* are steps inside the app, and Back moves between them.

```
Why we check* ─ Consent (1/4) ─ Status (2/4) ─ Photo check (3/4) ─┬─ passed ──────────────┬─ Document (4/4) ─ Preview* ─ Ready to send ─ In review
                                                                   └─ failed ─┬─ Try again │                                              │
                                                                              └─ A person checks: ID photo + selfie ─┘                 Approved | Rejected ─ Appeal* ─ Appeal in review
More information asked, or badge removed: back to the step that needs work, with a banner explaining why.
```

## Behaviour changes in this slice

There are no API changes. The app now reads `provider` from `POST /v1/verification/identity/session`. That field
was already in the response; the app ignored it.

| # | Change | Why |
| --- | --- | --- |
| B-1 | **Why we check**, a first screen before consent: why, who sees the document, that it is deleted after the decision, and what the badge says. Shown only until consent is given. | Brief, screen inventory B: "why we check and the deletion promise" |
| B-2 | **Verification consent** works like account consent (A-2): one unticked box, then Continue. Before this, one "I agree" button agreed straight away. | Brief: nothing pre-ticked. Same pattern as slice A. |
| B-3 | **"Step N of 4"** on consent, status, photo check and document | Brief: visible progress |
| B-4 | **Preview before sending.** A photo or PDF is shown first, with **Send this** and **Take again**. Before this, picking a file sent it at once. The file stays in the app's memory until it is sent, on a secure screen. | Brief: "preview, retake" |
| B-5 | **Test mode is shown only when it is real.** The pass or fail picker appears only when the server says its identity provider is `fake` and the app was not built for production. In a production build the picker's code and copy are left out of the app entirely. A real provider with no capture screen yet leads to **Ask a person to check**. Before this, the picker showed for every provider. | Checkpoint 1, decision 9; audit 5 |
| B-6 | **The appeal is its own screen.** The rejected screen shows the reason and one action, Appeal. The appeal screen asks for the new document and an optional note. | One task per screen |
| B-7 | **A loading error** shows Try again. Before, the screen kept a spinner with the error under it. | Missing state, audit 6 |
| B-8 | **Badge text:** "Marital status verified", with the explanation on tap. This applies on the approved screen and on Me. Discovery cards change in slice D. | Checkpoint 1, decision 7 |
| B-9 | **Close** at the end of the in-review, approved and appeal-in-review screens, as well as Back | A visible button for older members |
| B-10 | **Back on a local step** (Why, Preview, Appeal, replacing the document) goes one step back, for both the arrow and the phone's Back. Before, Back always left the whole flow. | Audit 2: "back leaves the whole flow" |

## Screens

### B1 Why we check (*local*)

**Purpose:** explain the check before asking for anything.

| | English | Telugu |
| --- | --- | --- |
| Heading | Why we check | మేము ఎందుకు పరిశీలిస్తాము |
| Line | Everyone here is free to marry. We check it once, with a document, so you can trust who you meet. | ఇక్కడ అందరూ వివాహానికి అర్హులు. మీరు కలిసే వారిని నమ్మగలిగేలా, ఒక పత్రంతో ఒక్కసారి పరిశీలిస్తాము. |
| Point | A person on our team reads your document and decides. | మా బృందంలోని ఒక వ్యక్తి మీ పత్రాన్ని చదివి నిర్ణయిస్తారు. |
| Point | It is encrypted, and only our reviewers can open it. Your matches never see it. | అది ఎన్‌క్రిప్ట్ చేయబడుతుంది. మా పరిశీలకులు మాత్రమే దాన్ని తెరవగలరు. మీ సంబంధాలు దాన్ని ఎప్పుడూ చూడరు. |
| Point | It is deleted after the decision. We keep only the result. | నిర్ణయం తర్వాత అది తొలగించబడుతుంది. ఫలితం మాత్రమే ఉంచుతాము. |
| Point | Then your profile shows "Marital status verified". | ఆ తర్వాత మీ ప్రొఫైల్‌పై "వైవాహిక స్థితి ధృవీకరించబడింది" అని కనిపిస్తుంది. |
| Action | Continue (`verify-why-next`) | కొనసాగించండి |

### B2 Consent (step 1 of 4)

This works as in A5:
- heading "How verification works";
- the server's text in a card (`verify-consent-text`);
- an unticked box, "I have read this and I agree" (`verify-consent-check`);
- **Continue** (`verify-agree`), off until the box is ticked;
- Back returns to B1.

### B3 Status (step 2 of 4)

**Layout:**
- heading "Which describes you?";
- the line "We ask for the document that fits: a court decree, or a death certificate.";
- three large choices: Divorced, Widowed and Legally separated (`claim-divorced`, `claim-widowed`,
  `claim-legally_separated`).

Choosing one moves on. The words are neutral, with no labels or judgement.

### B4 Photo check (step 3 of 4)

**Layout:**
- heading "Check it is really you";
- the existing line about the selfie and the ID photo;
- tips as icon lines: "Find good light", "Have your ID card ready";
- **Start the check** (`identity-start`).

**After Start:**
- Staging or local with the `fake` provider: a warning banner, "Test mode: no real check runs. Choose the
  result.", then **Simulate: check passed** and **Simulate: check failed** (`identity-pass`, `identity-fail`).
- Any other provider: "The photo check is not ready in the app yet. A person on our team can check instead.", then
  **Ask a person to check** (`human-review`).
  `TODO(owner)`: the chosen provider's capture SDK replaces this screen.

### B5 Check did not work

**Layout:**
- heading "The selfie check did not work";
- the number of tries left;
- the main action **Ask a person to check** (`human-review`);
- **Try again** (`identity-retry`) while tries are left.

### B6 A person checks (step 3 of 4)

**Layout:**
- heading "A person will check";
- the existing line;
- two upload slots, each with a tip and a camera button:
  - **Photo of your ID** (`id-camera`): "Lay the card flat in good light, with all four corners in the photo.";
  - **Selfie** (`selfie-camera`): "Face the light, with your whole face in the photo."

A slot that is done shows a tick and "Added". Each photo goes through B8 Preview.

### B7 Document (step 4 of 4)

**Layout:**
- heading "Add your court decree" or "Add the death certificate";
- the existing line: encrypted, seen only by reviewers, deleted after review;
- tips:
  - "Flat on a table, in daylight";
  - "Every word readable, all four corners in the photo";
  - "Several pages? A PDF is easiest";
- **Take a photo** (`doc-camera`), **Choose a photo** (`doc-gallery`) and **Choose a PDF** (`doc-pdf`).

### B8 Preview (*local*)

**Layout:**
- heading "Is it clear?";
- the line "Check that every word can be read and nothing is cut off.";
- the photo, or for a PDF a file card reading "PDF chosen";
- **Send this** (`preview-use`) and **Take again** or **Choose again** (`preview-retake`).

Back discards the file.

### B9 Ready to send (step 4 of 4)

**Layout:**
- heading "Ready to send";
- slots named by document: "Court decree" or "Death certificate", not the instruction "Add your…";
- the line "A person on our team will read it and decide. Your document is deleted after the decision.";
- the slots added so far, with ticks;
- **Add a new document** (`replace-document`), a text action;
- **Send for review** (`submit`), which stays off until the server says it can be sent.

### B10 In review

**Layout:**
- heading "Thank you. We are checking";
- three lines with icons: "Sent" (done), "A person on our team reads it" (now), and "You see the result here, and
  we send you a notification" (next);
- **Close** (`verify-done`).

No time is promised: see `docs/open-questions.md`, "Verification review time".

### B11 Approved

**Layout:**
- heading "You are verified";
- the line "Your profile now shows "Marital status verified". Your document has been deleted.";
- the badge (`VerifiedBadge`, key `badge`), with the explanation on tap;
- **Close**.

### B12 Rejected

**Layout:**
- heading "We could not verify this";
- the reason in plain words (`reason`);
- the reviewer's message, if there is one, in a card;
- "If you think this is wrong, you can appeal. Our team looks at it again.";
- **Appeal** (`appeal-start`).

### B13 Appeal (*local*)

**Layout:**
- heading "Your appeal";
- "We deleted your earlier document when we decided, so please add it again." (`appeal-needs-document`);
- the document slot, plus the ID and selfie slots when a person checked them, each through Preview;
- an optional note (`appeal-note`, up to 500 characters);
- **Send appeal** (`appeal`), which stays off until the server says it can be sent.

Back returns to B12.

### B14 Appeal in review

The existing heading and line, then **Close**.

### More information asked, and badge removed

The step that needs work shows a warning banner at the top:
- for more information: "We need a little more", with "Message from our team: ...";
- for a removed badge: "Please verify again", with the reason.

### Not available, loading, error

- **Not available:** the existing "not available yet" message.
- **Loading:** a skeleton.
- **Error:** `ErrorState` with Try again (`verify-load-error`).

## Accessibility

- Every upload slot reads as one group: its label, then "Added" or the tip.
- The camera buttons have text, not just icons.
- The preview image is labelled "Your photo, preview".
- Banners are live regions.
- The steps show "Step N of 4" as text, not only as a bar.
- At 200% text, the slots and buttons stack. Nothing scrolls sideways.

## Release builds

`test/release_copy_test.dart`:
- a production configuration never shows test-mode copy, even when the server reports the fake provider.

`test/release_copy_test.dart` also checks two things in the code:
- test-mode copy (`identityTest*`) is used in one file only, `test_identity_check.dart`;
- that widget is built only behind `testToolsCompiled`, a compile-time constant that is false when
  `APP_ENV=production`.

`python3 tool/check_release_copy.py <apk or aab>` checks the build itself:
- it reads the compiled Dart code (`libapp.so`) from the build;
- it fails if any test-mode string, English or Telugu, is in it;
- it also requires an ordinary string to be found, so it can't pass by not reading the file.

It runs in CI on a production APK, and in the release workflow on the bundle before upload. It was checked locally
both ways:
- the production APK passes;
- a staging APK fails, listing all six strings (`--expect-present` passes on it).

## Tests

- **`test/verification_test.dart`:** the existing flows, updated for Why, the consent tick, Preview and the appeal
  screen. Added:
  - Back from consent returns to Why;
  - Take again picks a new file and sends nothing;
  - the real provider leads to a person checking;
  - a load error, then Try again;
  - the more-information banner;
  - the approved badge opens its explanation.
- **`test/ui/screens/b_clear_to_match_golden_test.dart`:** 20 screens, in English and Telugu, at 100% and 200%
  text: 80 goldens.
- **`test/ui/screens/b_clear_to_match_a11y_test.dart`:** the same 20 screens against Android's tap-target, label
  and contrast guidelines.
- **`test/ui/components_test.dart`:** `UploadSlot`, `FilePreview` and `QuoteCard`, including Telugu at 200%.

## Screenshots

Every verification screen runs under Android's secure flag, so the emulator returns a black image for them. That
is correct, and it's step 10 of the demo. The visual record is therefore the goldens, rendered with the app's real
fonts:
- `B/screens-en-100.jpg`: English at 100% text;
- `B/screens-te-200.jpg`: Telugu at 200% text.

**Checked on the emulator against the local API** (as `9000000005`), by reading the screen's accessibility tree:
- Why;
- consent, with Continue off until the box is ticked;
- status: Widowed;
- the photo check;
- the test-mode banner;
- "check failed", then Ask a person;
- the ID photo and selfie, taken with the emulator camera, each through Preview;
- a PDF through Preview;
- Ready to send, listing all three as Added;
- Send for review;
- In review, then Close back to Me ("Continue verification").

**Not checked on the emulator:**
- rejected, appeal and approved, which need a decision in the admin console (staff sign-in with an authenticator
  code). These are covered by the widget tests and goldens. Kamala's case is now waiting in the review queue for
  demo steps 8 and 9;
- the real-provider path, which needs a server running a non-fake provider. It is covered by widget tests.

## Demo script

**Before you start:**
- The local stack must be running (`docs/local-testing.md`).
- Sign in as a member who has not verified, such as a fresh number with code `123456`. `9000000005` has
  already been sent for review in this slice's check, so it starts at step 8.
- For step 6 on the emulator, copy a PDF first: `adb push some.pdf /sdcard/Download/`.

1. On Me, tap **Start verification**. **Why we check** shows four promises. Tap Continue.
2. On the consent screen, Continue is off. Tick the box, then tap Continue.
3. Choose **Widowed**: the next screens ask for a death certificate.
4. Tap **Start the check**. The yellow test-mode banner shows (local build). Choose **Simulate: check failed**,
   then **Ask a person to check**.
5. Take the ID photo: the preview shows. Tap **Take again**, then **Send this**. Do the same for the selfie.
6. Choose **Choose a PDF**, pick any PDF, and tap **Send this**. On **Ready to send**, tap **Send for review**.
7. Note the three-line status and that no time is promised. Tap **Close**.
8. In the admin console (`localhost:8090`), reject the case with "name does not match". Reopen verification:
   the reason shows in plain words. Tap **Appeal**, add the PDF again, write a note and tap **Send appeal**.
9. In the admin console, approve. Reopen: **Marital status verified**. Tap the badge to read what it means.
10. Try to take a screenshot on any verification screen: Android refuses.
