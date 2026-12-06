# H · Me and settings

**Covers:**
- the **Me** tab, grouped into sections (checkpoint 1, decision 11);
- notifications, language, who sees what, pause, and fingerprint unlock;
- what you agreed to, and withdrawing verification;
- a copy of your data: a readable summary first, then an optional file to share (decision 5);
- deleting your account, with its consequences in plain words;
- sign out, and the links to plans, support, reports and feedback.

Support, My reports and the report flow are restyled in slice J; Plans in slice I. This slice links to them as they
are. All screens use the design system (`lib/ui/`). Telugu copy needs native review
(`apps/mobile/lib/l10n/glossary.md`).

## Flow

```text
Me ─┬─ Your profile ─── My profile · Who sees what · Plans and payment
    ├─ Safety and help ─ Help and support · My reports · Send feedback
    ├─ Settings ──────── Notifications · Language · Privacy and your data ─┬─ Pause (asks first)
    │                    Unlock with fingerprint (switch)                  ├─ What you agreed to
    │                                                                      └─ A copy of your data ─ summary ─ Share (warns first)
    └─ Account ───────── Sign out · Delete my account ─ what happens ─ asks once more
```

## Behaviour and API changes in this slice

**No API change.** One dependency, approved in checkpoint 1 decision 5: `share_plus` (BSD-3-Clause) for sharing the
data file, and `path_provider` (BSD-3-Clause) to find the app's private cache. Neither has a paid plan.

The file is written to the app's private cache and deleted as soon as the share sheet returns. share_plus keeps its
own copy in `cache/share_plus/` for the receiving app to read, so that copy is deleted when you leave the screen,
and on the next visit if the app was closed first.

| # | Change | Why |
| --- | --- | --- |
| H-1 | **Me is grouped into four sections** (Your profile, Safety and help, Settings, Account), with one row per item, an icon, and its state in words ("English", "Paused", "Verified"). Before: seven equal outlined buttons. | Decision 11; audit 3 |
| H-2 | **The verification card** is a design-system banner with one button. Verified members see the badge instead. | Design system |
| H-3 | **Notifications** explains where updates appear (the Updates button) and what we tell you about. It has no switches: phone notifications don't exist yet, and switches that control nothing would mislead. | Rule "no teaser notifications"; open question on push |
| H-4 | **Language** is its own screen with the two big choices from first run. | Brief: language under settings |
| H-5 | **Who sees what** is reachable from Me as well as from My profile. It is the existing screen from slice C. | Principle 3: control is visible |
| H-6 | **Pause** is a card that says the current state in words, with one button: **Pause my account** or **Turn off pause**. Pausing asks first and lists what happens. Before: a switch that paused at once. | One task per screen; no surprises |
| H-7 | **What you agreed to** uses cards with the date; withdrawing verification asks with the design-system dialog. | Design system |
| H-8 | **A copy of your data** opens its own screen: a readable summary (account, profile answers, matches, messages, requests, reports, consents, payments, as counts and dates). **Share as a file** warns first that anyone you send it to can read your messages, then shares a JSON file and deletes it from the phone. Before: raw JSON on screen. | Decision 5 |
| H-9 | **Delete my account** opens a screen with what happens: no one sees you from now on; your profile, photos and details are deleted within 24 hours; it can't be undone; Plus renewal stops at once and unused days are not refunded; payment records we must keep for accounts are kept without your name or number. Then **Delete my account** asks once more. The brief's "link to cancel the Play subscription" does not apply yet: payment is through Razorpay, and deletion stops renewal by itself (audit 8.10, decision 2). | Brief; audit 8.10 |
| H-10 | **Unlock with fingerprint** is a design-system `SwitchRow`. | Design system |
| H-11 | **Sign out** is a row in Account; delete is the last row, in red. | Audit 3 |

## Screens

### H1 Me

**Layout:**
- heading "Welcome, {name}", and the line "Your profile, your settings and help, all in one place." (`meBody`; the
  old `homeBody` described the earlier layout);
- the badge, or a banner "Get your Clear-to-Match badge" with **Start** or **Continue verification**
  (`open-verification`);
- **Your profile:** My profile (`open-profile`), Who sees what (`open-visibility`), Plans and payment
  (`open-plans`);
- **Safety and help:** Help and support (`open-support`), My reports (`open-my-reports`), Send feedback
  (`open-feedback`);
- **Settings:** Notifications (`open-notification-settings`), Language (`open-language`, state "English" or
  "తెలుగు"), Privacy and your data (`open-privacy`, state "Paused" when paused), Unlock with fingerprint
  (`biometric-switch`) when the phone supports it;
- **Account:** Sign out (`logout`), Delete my account (`delete-account`, red).

### H2 Notifications

- heading "Notifications";
- "Updates appear in the app, under **Updates** at the top of each tab.";
- "We only tell you about real things from real members: interest, a request, a new message, your verification, your
  reports and your plan. Never teasers.";
- "Phone notifications are coming in a later version.";
- **Open Updates** (`open-updates`).

### H3 Language

`LanguageSettingsScreen` (first run keeps its own `LanguageScreen`).

- heading "Language", the line "Choose the language for the app. You can change it any time.";
- `LanguageSwitch` (full): English, తెలుగు.

### H4 Privacy and your data

- heading "Privacy and your data";
- **Pause** card (`pause-card`): "Your account is active" or "Your account is paused", the existing help line,
  and **Pause my account** or **Turn off pause** (`pause-switch`). Pausing asks first (`confirm-yes`);
- **What you agreed to:** a card per consent (`consent-<purpose>`), with its wording and date; Withdraw
  (`withdraw-verification`) asks first (`withdraw-yes`);
- **A copy of your data** (`export`).

### H5 A copy of your data

- heading "A copy of your data", the line "Everything we hold about you today. Only you can see this.";
- **Get my data** (`export-load`), then the summary (`export-summary`): `FieldRow`s such as "Name · Lakshmi",
  "Messages · 24", "Matches · 2";
- **Share as a file** (`export-share`), which asks first: "Anyone you share this file with can read your messages
  and profile." The file is deleted from the phone after the share sheet closes.

### H6 Delete my account

- heading "Delete my account";
- `IconLine`s with what happens (H-9);
- pinned: **Delete my account** (`delete-continue`), which asks once more ("Delete your account?", `delete-yes`,
  the red button); and **Keep my account** (`delete-cancel`). The screen's button is the normal primary, not red:
  it only opens the confirmation, and red is kept for the step that acts.

| Text | English | Telugu |
| --- | --- | --- |
| Section | Your profile | మీ ప్రొఫైల్ |
| Section | Safety and help | భద్రత, సహాయం |
| Section | Settings | సెట్టింగ్‌లు |
| Section | Account | ఖాతా |
| Row | Who sees what | ఎవరు ఏం చూస్తారు |
| Row | Notifications | నోటిఫికేషన్‌లు |
| Row | Language | భాష |
| State | Paused | ఆపివేయబడింది |
| Notifications, 1 | Updates appear in the app, under Updates at the top of each tab. | అప్‌డేట్‌లు యాప్‌లోనే, ప్రతి ట్యాబ్ పైన "అప్‌డేట్‌లు" కింద కనిపిస్తాయి. |
| Notifications, 2 | We only tell you about real things from real members: interest, a request, a new message, your verification, your reports and your plan. Never teasers. | నిజమైన సభ్యుల నుండి నిజమైన విషయాలు మాత్రమే చెబుతాం: ఆసక్తి, అభ్యర్థన, కొత్త సందేశం, మీ ధృవీకరణ, మీ రిపోర్ట్‌లు, మీ ప్లాన్. ఆశపెట్టే సందేశాలు ఎప్పుడూ కాదు. |
| Notifications, 3 | Phone notifications are coming in a later version. | ఫోన్ నోటిఫికేషన్‌లు తర్వాతి వెర్షన్‌లో వస్తాయి. |
| Open Updates | Open Updates | అప్‌డేట్‌లు తెరవండి |
| Language line | Choose the language for the app. You can change it any time. | యాప్ భాషను ఎంచుకోండి. ఎప్పుడైనా మార్చుకోవచ్చు. |
| Active | Your account is active | మీ ఖాతా చురుకుగా ఉంది |
| Turn off pause | Turn off pause | ఆపివేతను తీసేయండి |
| Pause, title | Pause your account? | మీ ఖాతాను ఆపివేయాలా? |
| Pause, what happens | No one new sees you, and you get no suggestions. · Your matches and chats stay. · Turn it off any time. | కొత్తగా ఎవరూ మిమ్మల్ని చూడరు, మీకు సూచనలు రావు. · మీ సంబంధాలు, చాట్‌లు అలాగే ఉంటాయి. · ఎప్పుడైనా తీసేయవచ్చు. |
| Export line | Everything we hold about you today. Only you can see this. | ఈ రోజు మా దగ్గర మీ గురించి ఉన్నదంతా. ఇది మీరు మాత్రమే చూడగలరు. |
| Get | Get my data | నా డేటా తీసుకురండి |
| Share | Share as a file | ఫైల్‌గా పంపండి |
| Share, title | Share your data? | మీ డేటాను పంపాలా? |
| Share, warning | Anyone you share this file with can read your messages and profile. | ఈ ఫైల్ ఎవరికి పంపితే వారు మీ సందేశాలు, ప్రొఫైల్ చదవగలరు. |
| Delete, 1 | No one can see you from now on. | ఇప్పటి నుండి మిమ్మల్ని ఎవరూ చూడలేరు. |
| Delete, 2 | Your profile, photos and details are deleted within 24 hours. | మీ ప్రొఫైల్, ఫోటోలు, వివరాలు 24 గంటల్లో తొలగించబడతాయి. |
| Delete, 3 | This can't be undone. To come back, you would sign up again. | దీన్ని వెనక్కి తీసుకోలేరు. తిరిగి రావాలంటే మళ్లీ సైన్ అప్ చేయాలి. |
| Delete, 4 | If you have Plus, renewal stops at once. Unused days are not refunded. | మీకు ప్లస్ ఉంటే, రెన్యువల్ వెంటనే ఆగిపోతుంది. వాడని రోజులకు డబ్బు తిరిగి రాదు. |
| Delete, 5 | Payment records we must keep for our accounts are kept without your name or number. | మా లెక్కల కోసం ఉంచాల్సిన చెల్లింపు రికార్డులు మీ పేరు, నంబర్ లేకుండా ఉంచబడతాయి. |
| Keep | Keep my account | నా ఖాతా ఉంచండి |

## Shared pieces (design system)

- **`SectionRow`** gains an optional `icon` and a `destructive` style (red title, for Delete my account).
- **`SwitchRow`**: a labelled on/off row, 48dp, with an optional helper line. Read as "Unlock with fingerprint,
  switch, on".
- **`SectionHeading`**: a section title in a list, read as a heading.

## Accessibility

- Each row reads its title and state, then "button". Section titles are headings.
- Pause and delete never act on one tap; each asks first, with its consequence.
- The data summary is plain text rows, not a code block.
- Language choices are written in their own script.

## Tests

- **Existing:** `privacy_test.dart` (pause, consents, export) and `sign_in_test.dart` (fingerprint, delete, sign
  out), updated where the flow gained a step: pause asks first, export has its own screen, delete has its own
  screen before the final confirmation.
- **`test/settings_test.dart`** (new): the sections and rows; Language switches and the state updates;
  Notifications opens Updates; Who sees what opens; pause asks first and Cancel keeps it; the summary shows counts;
  Share warns first, shares a file and deletes it; Keep my account changes nothing.
- **`test/ui/screens/h_settings_golden_test.dart`** and **`h_settings_a11y_test.dart`:** every screen and state,
  in English and Telugu, at 100% and 200% text.

## Screenshots

- `H/screens-en-100.jpg` and `H/screens-te-200.jpg`: the 15 goldens in order (H1 four views, H2, H3, H4 four
  states, H5 three states, H6 two states).

**Checked on the emulator against the local API**, as Lakshmi (`9000000001`), by reading the accessibility tree:
- Me: the four sections and their rows, with "Notifications · In the app" and "Language · English". No fingerprint
  row, because the emulator has no fingerprint set up;
- Language: తెలుగు changed every word at once (the Back button read "వెనుకకు"); English changed it back, and Me read
  "Language · English";
- Notifications: the three lines; Open Updates opened Updates with "New message" and "You both said yes";
- Privacy: Pause my account asked first with its three lines; Cancel left "Your account is active";
- A copy of your data: nothing was fetched until Get my data, then the summary with "Phone · •••• 0001" and
  "Member since · Dec 5, 2026"; Share as a file warned first; Cancel shared nothing; Share opened Android's sheet with
  `second-chapter-data.json`;
- Delete my account: the five lines; Keep my account went back to Me, and the account stayed active.

**Found and fixed while checking:** share_plus copies the file into `cache/share_plus/` and keeps it until the next
share, so the data file stayed on the phone. Our own file was deleted, but the copy wasn't. Now the copy is deleted
when you leave the screen, and any leftover on the next visit. On the emulator: a leftover was cleared on opening the
screen, the copy stayed while the share sheet was open, and it was gone after Back. The test covers both.

**Found, not fixed (outside this slice):** the photo picker and the document picker leave their copies in the app's
cache, including the demo decree from slice B (`cache/file_picker/…/demo-decree.pdf`). The cache is private to the
app, but the rule is that verification documents are deleted. Listed in `docs/open-questions.md` with a proposed
fix.

**Not done on the emulator:** pausing, deleting the account and sharing to a real app. Each would change the shared
demo account. `privacy_test.dart`, `settings_test.dart` and `sign_in_test.dart` cover them against the fake API.

## Demo script

**Before you start:** the local stack must be running. Sign in as Lakshmi, `9000000001`, code `123456`.

1. Open **Me**. Four sections: Your profile, Safety and help, Settings, Account. Each row says where it leads.
2. Tap **Language**. Choose తెలుగు; the app changes at once. Choose English again.
3. Tap **Notifications**. Read where updates appear, then tap **Open Updates**.
4. Tap **Privacy and your data**, then **Pause my account**. Read what happens, then tap **Cancel**.
5. Tap **A copy of your data**, then **Get my data**. Read the summary. Tap **Share as a file**, read the warning,
   and tap Cancel.
6. Back on Me, tap **Delete my account**. Read what happens, then tap **Keep my account**.
7. Switch to Telugu and set the phone's text to its largest: nothing is cut off.
