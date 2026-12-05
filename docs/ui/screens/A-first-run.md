# A · First run and sign-in

**Covers:**
- language;
- welcome;
- phone;
- code;
- consent;
- name, gender and date of birth (the age gate);
- the under-18 message;
- the one-time fingerprint offer;
- unlock.

All screens are built from the design system (`lib/ui/`) and the shared `StepPage` layout:
- a top bar with Back and the language button;
- an optional "Step N of 4";
- the question as the one heading;
- a short line of help;
- the content;
- the main action pinned at the bottom, in reach of the thumb.

Telugu copy needs native review (`apps/mobile/lib/l10n/glossary.md`).

## Flow

```
first run:   Language ─ Welcome ─ Phone ─ Code ─┬─ Consent (1/4) ─ Name (2/4) ─ Gender (3/4) ─ Date of birth (4/4) ─┬─ Fingerprint offer* ─ Home
returning:                        Phone ─ Code ─┘                         (skipped when already done)             └─ Under 18: blocked
app open, fingerprint on:  Unlock ─ Home          (* once per phone, only if it can use a fingerprint or screen lock)
```

## Behaviour changes in this slice

These are listed because the brief asks for presentation-only changes, with every exception named. There are no
API changes.

| # | Change | Why |
| --- | --- | --- |
| A-1 | A **Welcome** screen after the first-run language choice: the promise and four trust points | Brief, screen inventory A |
| A-2 | **Consent:** the server's wording, then **one unticked box** that turns the Continue button on. Before this, a single "I agree" button agreed straight away. | Brief: "nothing pre-ticked". There is one purpose (account) with one server text (audit 8.7). Verification asks its own consent later; the screen says so. |
| A-3 | **Onboarding progress is kept on the phone.** The name, gender, date of birth and current step are saved in encrypted app storage (Android Keystore) at every step. Coming back later resumes where the member left off. Cleared after the identity is saved, on sign-out, on the under-18 block and on deletion. Nothing goes to the server before Finish. | Checkpoint 1, decision 6; audit 8.8 |
| A-4 | **"Step N of 4"** on consent, name, gender and date of birth | Brief: onboarding is a stepper with visible progress |
| A-5 | **A one-time fingerprint offer** after the first sign-in on this phone reaches Home, when the phone has a fingerprint or screen lock. "Yes" turns on the existing unlock setting (after one successful unlock), and "Not now" goes Home. It is never asked again on this phone. | CLAUDE.md: "biometric or passkey unlock after first login"; brief, screen A |
| A-6 | **Consent loading failure** shows an error with **Try again**. Before, the error stayed on screen with no way forward. | Missing state, audit section 6 |
| A-7 | **Bug fix: turning the app lock on.** The app asked the phone to unlock with an empty reason. Android's unlock plugin refuses that, so the lock never turned on and the button kept spinning. This affected the existing switch on the Me screen as well. The prompt now shows "Unlock Second Chapter" (`biometricReason`). | Found on the emulator while checking A10 |

The fingerprint offer survives a restart. If the app is closed before onboarding is finished, the offer still
appears when the member reaches Home.

## Screens

### A1 Language

**Purpose:** pick the app language before anything else.

**Layout:**
- the heading in both languages: "Choose your language" and "మీ భాషను ఎంచుకోండి";
- two large choices, each written in its own script: English and తెలుగు (`LanguageSwitch`, keys `lang-en` and
  `lang-te`);
- no step number and no back button.

Choosing a language applies it at once and opens Welcome in that language.

**States:**
- loading: n/a (local);
- error: n/a.

**Accessibility:**
- each choice is a radio button named in its own language;
- TalkBack reads both headings.

### A2 Welcome

**Purpose:** say what Second Chapter promises before asking for anything.

**Layout:**
- the heading;
- one line;
- four trust points, each an icon and one sentence;
- the main action, **Get started** (`welcome-start`);
- Back returns to the language choice.

| | English | Telugu |
| --- | --- | --- |
| Heading | Welcome | స్వాగతం |
| Line | A respectful place to begin again. | (existing `helloBody`) |
| Point 1 | Everyone you are shown has been checked by a person on our team: free to marry. | మీకు చూపించే ప్రతి ఒక్కరూ వివాహానికి అర్హులని మా బృందంలోని ఒక వ్యక్తి పరిశీలించారు. |
| Point 2 | You decide what each match sees, and when. | ప్రతి సంబంధానికి ఏమి కనిపించాలో, ఎప్పుడు కనిపించాలో మీరే నిర్ణయిస్తారు. |
| Point 3 | Chatting with someone who also said yes is always free. | మీరిద్దరూ అవును అన్న తర్వాత చాట్ ఎప్పుడూ ఉచితం. |
| Point 4 | Delete means deleted. Your documents are removed after the check. | తొలగిస్తే నిజంగా తొలగిపోతుంది. తనిఖీ తర్వాత మీ పత్రాలు తొలగించబడతాయి. |
| Action | Get started | ప్రారంభించండి |

**Accessibility:** the points are plain text with decorative icons, read in order.

### A3 Phone

**Purpose:** get the mobile number that becomes the account.

**Layout:**
- heading "Your mobile number";
- the line "We will send a 6-digit code to this number on WhatsApp.";
- `InputField` with a +91 prefix, its label above it and a helper showing the format (`phone`);
- the main action **Send code** (`send-code`).

**States:**
- busy: the button spinner, with taps ignored;
- invalid number: the field error, with an icon;
- WhatsApp failed: the error plus **Send by SMS instead** (`use-sms`);
- rate limited and locked: the server's wait time in words;
- offline: the network error, then the member taps Send code again.

**Accessibility:**
- the number field is announced as "Mobile number, edit box";
- autofill offers the phone's own number.

### A4 Code

**Purpose:** prove the member owns the number.

**Layout:**
- heading "Enter the code";
- where the code was sent, with the number masked;
- `OtpField` (`code`), which signs in by itself when the sixth digit arrives (from autofill or typing);
- **Sign in** (`verify`) for anyone who prefers to press;
- under it, either the countdown "You can ask for a new code in N seconds." (`resend-timer`) or **Send a new code**
  (`resend`), plus **Send by SMS instead** when offered;
- **Change number** (a text action) and Back both return to the phone screen.

**States:**
- busy;
- wrong code: tries left, and resend shows at once;
- expired: "ask for a new one";
- locked: minutes to wait;
- offline.

**Accessibility:**
- one real field drawn as six boxes, so TalkBack, paste and SMS or WhatsApp autofill all work;
- the error is a live region.

### A5 Consent (step 1 of 4)

**Purpose:** agree to the account purpose, knowingly and without anything ticked in advance.

**Layout:**
- heading "Before we begin";
- the server's exact text in a white card (`consent-text`), in the member's language;
- the note "Verification has its own consent. We ask when you start it.";
- an unticked checkbox, "I have read this and I agree" (`consent-check`);
- **Continue** (`agree`), off until the box is ticked.

**States:**
- loading: a skeleton;
- error: `ErrorState` with Try again;
- busy.

**Accessibility:**
- the checkbox row is one large tap target, read as "checkbox, not checked";
- the consent text is read before it.

### A6 Name (2 of 4) · A7 Gender (3 of 4) · A8 Date of birth (4 of 4)

**Purpose:** the identity only the member sets. It is saved on the phone at every step and sent once, at Finish.

**Name:**
- `InputField` (`name`);
- the help line "Use the name you want matches to see. Only you can change it.";
- **Continue** (`name-next`);
- an empty name shows an error.

**Gender:** two large choices, **A woman** and **A man** (`gender-woman`, `gender-man`). Choosing one moves on.

**Date of birth:**
- Day, Month and Year as three short number fields (`dob-day`, `dob-month`, `dob-year`), each with its label above;
- the example line "For example: 5 / 3 / 1972";
- **Finish** (`finish`);
- an impossible date shows "Please enter a real date of birth." before anything is sent.

**Accessibility:** each date field has its own label. The order is day, month, year, as people in India write dates.

### A9 Under 18

The existing message, "Sorry, you must be 18 or older", with nothing stored but the fact that sign-up was blocked
(server). The device draft is deleted too. There is no action.

### A10 Fingerprint offer (once)

**Purpose:** offer the app lock after the first sign-in, as the spec asks.

| | English | Telugu |
| --- | --- | --- |
| Heading | Lock the app with your fingerprint? | యాప్‌ను మీ వేలిముద్రతో లాక్ చేయాలా? |
| Line | Keep your chats private: Second Chapter will ask for your fingerprint or screen lock each time it opens. You can change this any time under Me. | మీ చాట్‌లను గోప్యంగా ఉంచండి: Second Chapter తెరిచిన ప్రతిసారీ మీ వేలిముద్ర లేదా స్క్రీన్ లాక్ అడుగుతుంది. దీన్ని ఎప్పుడైనా 'నేను' విభాగంలో మార్చవచ్చు. |
| Main action | Yes, lock it (`biometric-yes`) | అవును, లాక్ చేయండి |
| Second action | Not now (`biometric-later`) | ఇప్పుడు కాదు |

If the fingerprint check is cancelled, the lock stays off and the app goes Home anyway.

### A11 Unlock

**Layout:**
- heading "Welcome back";
- the line "Use your fingerprint or screen lock to open Second Chapter.";
- **Unlock** (`unlock-button`);
- **Sign in with a code instead** (`sign-in-again`).

The fingerprint icon is decorative, and its size no longer shrinks the text area (audit A7).

## Tests

- **`test/sign_in_test.dart`:** the existing flows, updated for Welcome, the consent tick and the fingerprint offer.
  Added:
  - Back on Welcome returns to the language choice;
  - the draft resumes after a restart;
  - the draft is cleared on Finish and on sign-out;
  - the offer appears once, never without a fingerprint or screen lock, and still after a restart mid-onboarding;
  - consent retries after an error;
  - a bad number marks the field, while a sending failure shows a banner.

  The fake unlock now refuses an empty reason, as the real plugin does (A-7).
- **`test/ui/screens/a_first_run_golden_test.dart`:** every screen above in English and Telugu, at 100% and 200%
  text, on a 412 × 915 phone.
- **`test/accessibility_test.dart`:** the existing guideline checks.

## Emulator screenshots

`A/` holds screenshots from the Android emulator against the local API: language, Welcome in Telugu and in
English, phone, code, consent before and after the tick, name, gender (after closing and reopening the app), the
date error, the fingerprint offer and Welcome back. `A/contact-sheet.jpg` shows them together. The system's
own PIN prompt can't be captured, because Android blocks screenshots of it.

## Demo script

**Before you start:**
- `9000000005` has already been used for this demo. To see the whole first run, reset the local database
  (`docs/local-testing.md`), or use any unused number: in Development, 123456 works for every number.
- The fingerprint offer needs a phone, or emulator, with a screen lock. On the emulator, run
  `adb shell locksettings set-pin 1234`.

1. Clear the app's data, or install fresh, and open it. Choose **తెలుగు**: Welcome appears in Telugu. Switch to
   English with the top-right button.
2. Tap **Get started**. Enter `9000000005` and tap **Send code**. In Development the code is `123456`.
3. Type the code: it signs in by itself at the sixth digit.
4. On **Before we begin**, notice Continue is off. Tick the box, then tap **Continue**.
5. Enter a name, tap Continue, then **close the app** from recent apps. Open it again: you are back on Gender with
   the name kept.
6. Choose a gender. For the date, try `31 / 2 / 1980` and tap Finish: the error shows. Fix it to a real adult date
   and tap Finish.
7. Accept **Yes, lock it**, then confirm your fingerprint or PIN.
8. Close and reopen the app: **Welcome back** asks for your fingerprint.
9. Set the phone's text size to the largest and repeat steps 2 to 4: nothing is cut off.
