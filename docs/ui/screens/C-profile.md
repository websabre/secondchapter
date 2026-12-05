# C · Profile

**Covers:**
- the profile hub, with a completeness hint that doesn't pressure;
- details: city, languages, family name, community;
- the Chapter Card, as guided steps, with a "Who sees this" choice for each answer;
- the one line;
- photos, with their review status, the reason when one isn't approved, and an appeal;
- who sees what, all fields on one screen;
- "See it as a match sees it", a preview at each step of the Reveal Ladder.

All screens use the design system (`lib/ui/`) and `StepPage`. The photo screens run under Android's secure flag.
Telugu copy needs native review (`apps/mobile/lib/l10n/glossary.md`).

## Flow

```
Me ─ My profile ─┬─ Where you live and languages
                 ├─ Chapter Card: question 1 … N, each with "Who sees this" ─ Save
                 ├─ One line (with "Who sees this")
                 ├─ Photos ─ Take or choose ─ Preview ─ Use this photo
                 ├─ Who sees what
                 └─ See it as a match sees it (steps 0 to 4)
```

## Behaviour changes in this slice

There are no API changes. The preview uses the existing `GET /v1/me/profile/preview?rung=`, which the app did not
call before.

| # | Change | Why |
| --- | --- | --- |
| C-1 | **"Who sees this" in each Chapter Card question.** It shows the answer's current step, with **Change** to pick another. The choice is saved with the card: the card first, then the steps if any changed, using the two existing calls. Marital status is fixed and says why. | Brief: "a rung chooser per field"; principle 3 |
| C-2 | **See it as a match sees it.** A new screen shows the member's own card at steps 0 to 4, from the server's own projection, so it matches what others really see. | Brief, inventory C; audit 7 (principle 3 not met) |
| C-3 | **Photos.** The member can take a photo or choose one. It shows on a preview first, with **Use this photo** and **Take again** or **Choose again**. Deleting asks first, in plain words. Before this, a photo from the gallery was sent at once, and Delete deleted at once. | Brief: dignity and control; same pattern as B-4 |
| C-4 | **"What matters most" stops at 5.** At 5, the other choices are switched off and a line explains why. The server already refuses more than 5; before, the member found out only on Save. | Errors say what to do |
| C-5 | **The hub shows each part's state in words:** Done, Not filled in yet, Needs a change, Waiting for review, Nothing added yet. It also shows "N of 4 parts filled in". The complete line now says "All required questions are answered." because photos and the one line are optional. | Brief: "a completeness hint without pressure"; audit 3 (status styles) |
| C-6 | **Details:** the city is chosen from a list in a sheet, and languages are large tick rows. Each field says who sees it. | Design system; principle 3 |
| C-7 | **A hub loading error** shows Try again. Before, it showed an error line with no way forward. | Missing state, audit 6 |
| C-8 | **The one line has "Who sees this"** on its own screen. Its status shows in a banner, with the reason and an appeal when it isn't approved. | Principle 3; consistent with photos |

## Shared pieces (design system)

- **`OptionList`:** large single or multiple choice rows, each a full-width tap target. Keys are `opt-<value>`.
- **`PickerField`:** looks like an input. Tapping it opens a sheet with the choices (the city).
- **`SectionRow`:** a hub row with a title, a state in words and a chevron.
- **`RungChooser`:** "Who sees this: <step>" with **Change**, which opens a sheet with the five choices, each
  explained. A locked variant shows the reason instead.
- **`ModerationBanner`:** the review state of a photo or line, in words, with an icon, so it never relies on colour
  alone.

## Screens

### C1 My profile

**Layout:**
- heading "My profile";
- the line: complete or incomplete (C-5);
- the parts line, "3 of 4 parts filled in", then "Add the rest when you are ready.";
- the rows (each `section-*`):
  - Where you live and languages;
  - Your Chapter Card;
  - A line about you;
  - Photos;
  - Who sees what, and when;
- the main action, **See it as a match sees it** (`open-preview`).

**States:**
- loading: a skeleton;
- error: `ErrorState` with Try again.

| Text | English | Telugu |
| --- | --- | --- |
| Parts | {done} of {total} parts filled in | {total}లో {done} భాగాలు పూర్తయ్యాయి |
| No pressure | Add the rest when you are ready. | మిగతావి మీకు వీలైనప్పుడు జోడించండి. |
| Complete | All required questions are answered. | అవసరమైన ప్రశ్నలన్నింటికీ జవాబిచ్చారు. |
| States | Done · Not filled in yet · Needs a change · Waiting for review · Nothing added yet | పూర్తయింది · ఇంకా నింపలేదు · మార్పు అవసరం · పరిశీలన కోసం వేచి ఉంది · ఇంకా ఏమీ జోడించలేదు |
| Preview button | See it as a match sees it | ఎలా కనిపిస్తారో చూడండి (shorter than a literal translation, so it fits on one line at 200%) |

### C2 Where you live and languages

**Fields:**
- **City** (`city`, a `PickerField`). Helper: "Matches see your city."
- **Languages you speak** (`OptionList`, multiple, keys `lang-<code>`).
- **Family name** (`family-name`). Helper: "Shown only after you both share family name and phone number."
- **Community** (`community`). Helper: "Optional. Shown only on your full card."

Ends with **Save** (`save-details`). A server error shows as a banner.

### C3 Chapter Card (question N of M)

**Layout:**
- "Question N of M", with the progress bar;
- the question as the heading;
- `OptionList` (`opt-<value>`);
- the `RungChooser` for this answer;
- **Next** (`card-next`), off until a required question is answered; on the last question, **Save**
  (`save-card`).

The questions:
- marital status;
- children;
- who the children live with, only when there are children;
- who you live with;
- moving for marriage;
- monthly obligations (optional);
- what matters most (optional, up to 5).

At 5 picks: "You chose 5. Remove one to choose another." Back moves to the previous question.

| Text | English | Telugu |
| --- | --- | --- |
| Progress | Question {current} of {total} | {total}లో {current}వ ప్రశ్న |
| Who sees this | Who sees this | ఇది ఎవరు చూస్తారు |
| Change | Change | మార్చండి |
| Locked | Always shown: it is what you are verified for. | ఎప్పుడూ కనిపిస్తుంది: మీరు ధృవీకరించబడినది దీని కోసమే. |
| Limit | You chose 5. Remove one to choose another. | మీరు 5 ఎంచుకున్నారు. మరొకటి ఎంచుకోవాలంటే ఒకటి తీసివేయండి. |

**The rung sheet:** the heading "Who sees this answer?", then five choices, using the existing `rung_0` to `rung_4`
words:
- Everyone who sees your card;
- After you both like each other;
- After clear photos are shared;
- After name and phone are shared;
- Only on your full card.

### C4 One line

**Layout:**
- `InputField`, several lines, with a counter (`one-line`) and the existing hint;
- the review banner (`line-status`):
  - Waiting for review (info);
  - Approved (success);
  - Not approved (warning): the reason (`line-reason`), an optional note (`line-appeal-note`) and **Appeal**
    (`line-appeal`);
  - Appeal sent (info);
- the `RungChooser`;
- **Save** (`save-line`).

### C5 Photos

**Layout:**
- the existing line: up to 6, each checked by a person, location removed;
- "Matches see your photos blurred at first, and clear only when you both agree.";
- the tips: "Just you, with your face clear" and "A recent photo";
- one card per photo (`photo-<id>`):
  - the photo;
  - the review banner, with the reason and **Appeal** (`photo-appeal-<id>`) when it isn't approved;
  - **Delete** (`photo-delete-<id>`), which confirms first;
- **Take a photo** (`photo-camera`) and **Choose a photo** (`add-photo`), or at 6 photos: "You have 6 photos, the
  most allowed. Delete one to add another."

**Preview:**
- heading "Is it a good photo of you?";
- the photo;
- **Use this photo** (`photo-use`) and **Take again** or **Choose again** (`photo-retake`).

**Delete confirmation:**
- heading "Delete this photo?";
- the consequence "It is removed from your profile and deleted from our storage.";
- **Delete**, or Cancel.

### C6 Who sees what

**Layout:**
- the existing line;
- one `RungChooser` per answer (`rung-<field>`), with marital status locked;
- **Save** (`save-visibility`).

### C7 See it as a match sees it

**Layout:**
- heading "As a match sees you";
- the line "Move along the ladder to see what each step shows.";
- the ladder (`RungIndicator`), then **Steps shared**, a `NumberStepper` (`preview-rung`) from 0 to 4. Its buttons
  read "One less: Steps shared" and "One more: Steps shared";
- your card (`ProfileCard`):
  - the photo: hidden at step 0, blurred at 1, clear from 2;
  - your first name, age and city;
  - the badge, if verified;
  - your one line;
- the answers they can see at this step, each with its question;
- from step 3, your family name and phone number;
- from step 4, your community;
- "{n} more answers are hidden at this step." (`preview-hidden`);
- "Matches also see when you were last active and how often you reply."

**States:** a skeleton while loading; an error with Try again.

## Accessibility

- Every choice row is a full-width radio button or checkbox with its label.
- The rung chooser reads "Who sees this: Everyone who sees your card, Change, button".
- Review states are words with an icon, never colour alone.
- Own photos are labelled "Your photo, N of M", with the status read after it.
- At 200% text the rows stack and nothing scrolls sideways.

## Tests

- **`test/profile_test.dart`:** the existing flows, updated. Added:
  - the rung chosen in a question is saved;
  - marital status is locked;
  - the limit of 5;
  - a photo goes through preview, and Take again sends nothing;
  - delete confirms first;
  - the preview at steps 0, 2 and 4;
  - the hub's states and its Try again;
  - who sees what, with the sheet.
- **`test/ui/screens/c_profile_golden_test.dart`:** every screen in English and Telugu, at 100% and 200% text.
- **`test/ui/screens/c_profile_a11y_test.dart`:** the same screens against the tap-target, label and contrast
  guidelines.

## Screenshots

The photo screens and the preview run under Android's secure flag, so the emulator returns a black image for them.
The visual record is the goldens, rendered with the app's real fonts:
- `C/screens-en-100.jpg`: English at 100% text;
- `C/screens-te-200.jpg`: Telugu at 200% text.

In the goldens, scripts the app doesn't bundle (Hindi, Tamil and others in the language list) draw as boxes. On the
phone they draw correctly; the emulator check confirmed it.

**Checked on the emulator against the local API** (as `9000000005`, Kamala), by reading the screen's
accessibility tree:
- the hub, with "0 of 4", then "2 of 4" and "3 of 4" as parts were filled in, and each row's state in words;
- details: the city sheet and languages, saved;
- the Chapter Card, 7 questions with children: "Question N of 7", marital status locked, the rung changed to
  "After clear photos are shared", and at 5 picks the other choices switched off with the line. The server
  accepted the card;
- the preview at steps 0, 2, 3 and 4, from the server's projection: at 0 the children answer is hidden ("4 more
  answers are hidden"); at 2 it shows; at 3 the family name and phone show; at 4 "Nothing is hidden at this step.";
- a photo chosen in the system picker, through the preview ("Is it a good photo of you?", Use this photo, Choose
  again), then "Waiting for review" on the photo and on the hub;
- Delete: the confirmation with its consequence, then Cancel kept the photo;
- the one line, typed and saved, with the counter and its review banner.

**Found and fixed during the check:** with no approved photo yet, the preview at step 2 said "Photo appears when
you both say yes", which is wrong at that step. It now shows the plain placeholder (test added).

**Not checked on the emulator:**
- a rejected photo or line and its appeal, which needs a moderation decision in the admin console. Covered by the
  widget tests and goldens;
- Telugu at 200% on the phone. Covered by the goldens.

## Demo script

**Before you start:** the local stack must be running. Sign in as a member who has finished onboarding, such as
`9000000005` with code `123456`.

1. On Me, tap **My profile**. Note the parts line, "N of 4 parts filled in", and each row's state in words.
2. Open **Your Chapter Card**. Each question shows "Question N of M". On marital status, "Who sees this" is locked
   and says why.
3. On **children**, choose 2. On the next question, tap **Change** under "Who sees this" and pick "After clear
   photos are shared".
4. On **What matters most**, pick five: the rest switch off and the line explains why. Tap **Save**.
5. Open **Photos**, tap **Choose a photo**, pick one, look at the preview, then tap **Use this photo**. It shows
   "Waiting for review".
6. Tap **Delete** on it: the confirmation says what happens. Cancel.
7. Back on My profile, tap **See it as a match sees it**. At step 0 the photo is hidden and the line says how
   many answers are hidden. Tap **+** under "Steps shared" twice: the children answer you set in step 3 appears.
8. Tap **+** twice more: your family name and phone show at step 3, and everything at step 4 ("Nothing is hidden
   at this step.").
9. Switch to Telugu with the top-right button, and set the phone's text to its largest: nothing is cut off.
