# Design system

The mobile app's look comes from one place: `apps/mobile/lib/ui/`. Screens import `package:second_chapter/ui/ui.dart`
and build only from what it exports. A colour, size, radius, duration or font name written anywhere else is a bug.

The token values are set A, "Teal and marigold", which the owner chose at checkpoint 2. Its colour table and
contrast ratios are in [tokens.md](tokens.md).

## Files

| File | Holds |
| --- | --- |
| `lib/ui/tokens.dart` | Every value: `AppColors`, `AppType`, `AppSpace`, `AppRadius`, `AppSize`, `AppElevation`, `AppMotion` |
| `lib/ui/theme.dart` | `AppTheme.light()`, a Material 3 theme built only from the tokens. The app uses it (`lib/app.dart`). |
| `lib/ui/components/*.dart` | The components listed below |
| `lib/ui/gallery/gallery.dart` | The hidden gallery, and the list of components and states that the golden tests render |
| `lib/main_gallery.dart` | The gallery's only entry point |

## Rules the tokens enforce

- **Text:**
  - body text is 18sp with a line height of 1.5, because Telugu stacks vowel signs above and below the line;
  - nothing anywhere is smaller than 16sp (a test checks every theme style);
  - only Regular and SemiBold are used: those are the two weights bundled, and no italics.
- **Fonts:** Noto Sans, with Noto Sans Telugu as the fallback. Both are bundled under the SIL OFL
  (`apps/mobile/assets/fonts/OFL.txt`), so no font is downloaded at run time.
- **Text size is never clamped.** Everything is tested at 200%. At 200%:
  - buttons and pills grow taller instead of cutting off words;
  - icons that sit next to words grow with the text, up to 2× (`ScaledIcon`);
  - decorative icons keep their size.
- **Colour:**
  - every text and background pair used together is listed in `AppColors.textPairs`, and a test checks each one
    for WCAG AA (4.5:1 for text, 3:1 for outlines);
  - status is always an icon plus words, never colour alone;
  - marigold appears only on the verified badge.
- **Spacing:** an 8dp grid (4, 8, 12, 16, 20, 24, 32), with 20dp left and right screen padding.
- **Touch:**
  - anything tappable is at least 48dp;
  - primary and secondary buttons are 56dp tall and full width;
  - primary actions go in the lower half of the screen.
- **Elevation:** screens and cards are flat. Only a bottom sheet or dialog lifts.
- **Motion:**
  - 200 ms ease-out;
  - `AppMotion.of(context)` returns zero when the phone asks to reduce motion, and sheets and dialogs use it;
  - the loading skeleton doesn't move at all.

## Components

All components are in `lib/ui/components/`. Each one is rendered in the gallery in every state listed here, and
has goldens in English and Telugu at 100% and 200%.

| Brief name | Class | States | What the screen reader hears |
| --- | --- | --- | --- |
| PrimaryButton | `PrimaryButton` | default, with icon, busy, disabled | Label. When busy: "label, Loading", and taps are ignored. |
| SecondaryButton | `SecondaryButton` | default, with icon, busy, disabled | Label |
| TextAction | `TextAction` | default, with icon, destructive | Label |
| InputField (helper and error) | `InputField`, `FieldError` | empty with helper, filled, error | The label is merged with the field ("Mobile number, edit box"). The error is a live region. |
| OtpField | `OtpField` | empty, partly typed, error | One real field (autofill, paste and TalkBack all work), drawn as six boxes |
| ProfileCard | `ProfileCard` | suggestion with actions, match | Name and age as a heading |
| PhotoTile (rung states) | `PhotoTile` + `PhotoReveal` | hidden, blurred, clear | "Photo appears when you both say yes" / "Blurred photo…" / "Photo of {name}" |
| VerifiedBadge | `VerifiedBadge` | default; tap opens the detail sheet | "Marital status verified", button |
| ActiveBadge | `ActiveBadge` | today, N days ago | Text |
| ReplyRateChip | `ReplyRateChip` | percent, new member | Text |
| RungIndicator | `RungIndicator` | 0 to 4 rungs | One item: "N of 4, Shared so far: …, Next: …" |
| StatusPill | `StatusPill` + `RequestStatus` | sent, seen, accepted, declined, expired, withdrawn | Text. Unknown API codes show as Sent. |
| ChatBubble | `ChatBubble` + `Delivery` | theirs, mine sending, sent, seen, not sent | A message that isn't sent shows "Not sent. Tap to try again" as a button |
| EmptyState | `EmptyState` | icon, title, body, optional action | Title as a heading |
| ErrorState with retry | `ErrorState` | offline, other failure | Live region, then "Try again" |
| LoadingSkeleton | `LoadingSkeleton` | card, list | "Loading", once |
| Banner (info and warning) | `AppBanner` + `BannerKind` | info, warning, success, error; optional title, action, dismiss | Text; the dismiss button has a name |
| BottomSheet | `AppBottomSheet`, `showAppBottomSheet` | title, icon, body, content, stacked actions | Title as a heading |
| ConfirmDialog | `ConfirmDialog`, `showConfirmDialog` | plain-words consequences list; destructive | Returns true only for the confirm button |
| PlanCard | `PlanCard` | selected, not selected | Radio choice (checked, in a group) |
| LanguageSwitch | `LanguageSwitch` | full (two big choices), compact (top bar) | Each language written in its own script |
| Stepper | `StepProgress`, `NumberStepper` | progress "Step 2 of 5"; number with − and +, disabled at its limits | "Step 2 of 5"; buttons "One less: Age from" and "One more: Age from" |
| (shared) | `Pill`, `ScaledIcon` | n/a | Building blocks for the components above |

**Added by the screen slices.** These are in `components/page.dart`. They are tested in
`test/ui/components_test.dart` and shown in the screen goldens (`test/ui/screens/`), not in the gallery.

| Class | Slice | States | What the screen reader hears |
| --- | --- | --- | --- |
| `StepPage` | A | with or without step, back, top actions, one or two pinned actions | Title (and subtitle) as headings; "Step N of M" |
| `IconLine` | A | n/a | The text; the icon is decorative |
| `CheckRow` | A | ticked, not ticked (never ticked by the app) | "checkbox, not checked", with the label |
| `QuoteCard` | B | n/a | The text |
| `UploadSlot` | B | to do (tip and buttons), done (tick and "Added") | One group: label, then "Added" or the tip; then the buttons |
| `FilePreview` | B | photo, PDF, picture that can't be drawn | "Your photo, preview", or "PDF chosen" |
| `OptionList` | C | single (radio) or multiple (tick boxes); options switched off at a limit | Each row: "label, radio button" or "checkbox", checked or not |
| `PickerField` | C | empty with hint, chosen; opens a sheet of choices | "Label, value, button", with the helper |
| `SectionRow` | C | with state in words; attention ("Needs a change", with an icon) | "Title, state", button |
| `RungChooser` | C | open (with Change and its sheet), locked (with the reason) | "Who sees this, step", then "Change", button |
| `ModerationBanner` | C | waiting, approved, not approved (with reason), appeal sent | Live region: the state, and the reason |
| `FieldRow` | C | n/a | "Question, answer", read together |

**Changed in slice D:**
- `TextAction` takes an optional `badge` (a count in a marigold pill) and `badgeLabel`. Updates uses them, read as
  "Updates, 3 new".
- `StepPage.wrapActions`: a tab's top bar (Updates and the language button) wraps onto a second line instead of
  overflowing at 200% text on a small phone. Other screens keep the standard app bar.
- `ProfileCard.photoAspectRatio`: 4:5 by default. Suggestions use 16:9, because at step 0 the photo is always hidden.

**Changed in slice E:**
- `ChatRow` (`components/chat.dart`): one conversation in the Chats list. The first letter of the name in a circle
  (no photo, so the list needs no secure flag), name, time and unread pill on one line, the preview (bold when
  unread), and an optional note with an icon. Read as one item: "Ravi, Yesterday, You: See you soon, 2 unread
  messages".
- `LadderStep` and `LadderState` (`components/profile.dart`): one Reveal Ladder step, with its number, name, what
  it shows, its state in words with an icon (open, waiting for them, they asked, not shared, later), and one action.
- `showConfirmDialog` takes an optional `confirmKey` (default `confirm-yes`), so screens can keep existing keys.
- `ProfileCard.photoKey` is passed to its `PhotoTile`, so tests can find which photo variant is shown.

**Changed in slice F** (`components/requests.dart`):
- `SegmentTabs`: two to four labelled choices in one row, one selected, each at least 48dp, labels wrapping at 200%.
  Read as "Received, selected, button". Replaces Material's `SegmentedButton` on Requests.
- `RequestCard`: one like or number request: initial and name, what it is, then at full width a `StatusPill` and
  history lines, then an action slot. Everything but the actions reads as one item.
- `InitialAvatar` (`components/chat.dart`): the first-letter circle, shared by `ChatRow` and `RequestCard`.

**Changed in slice G** (`components/chat.dart`, `components/buttons.dart`):
- `ChatComposer`: the message box and a labelled Send button. Busy while sending; an empty box sends nothing (never
  greyed out). At text scale 1.5 and above, Send moves under the box.
- `DayDivider`: a day line in a conversation, read as a heading.
- `PrimaryButton.expand` (default true): false only beside another control, such as Send next to the chat box.

**Changed in slice H** (`components/forms.dart`):
- `SectionRow` gains an optional leading `icon` and a `destructive` style (red title and icon), used only for
  Delete my account.
- `SectionHeading`: a section title inside a list, read as a heading.
- `SwitchRow`: a labelled on/off row, at least 48dp, with an optional helper line. Read as "Unlock with fingerprint
  or screen lock, switch, off". Replaces Material's `SwitchListTile` on Me.

**Used in slice I:** `PlanCard` as designed, one choice among plans, with its feature list left empty (Plus's
unlocks are listed once above the cards). No new component.

**Changed in slice J** (`components/support.dart`):
- `CaseCard`: one request for help or one report: a title and a subtitle, a `CaseStatusPill`, history lines, and an
  action slot. The tap target and the summary are one accessibility node ("…, Waiting for us, …, button"); the
  actions stay separate.
- `CaseStatus` and `CaseStatusPill`: waiting, answered, closed, checking, decided. Each has its own icon and words.

**Changed in slice K** (`components/page.dart`):
- `StepPage` gains `icon`, a large icon above the heading, and `announce`, which makes the heading and body a live
  region. Both are used by the full-screen system states; other screens are unchanged.

**Name changes:**
- Flutter already has classes called `Banner`, `BottomSheet` and `Stepper`, so the brief's names became `AppBanner`
  and `AppBottomSheet`.
- The brief's "Stepper" became two components: `StepProgress` for flow progress (onboarding is a stepper) and
  `NumberStepper` for the from/to age choice (checkpoint 1, decision 10).

**Not part of a component:**
- **Payment method.** `PlanCard` shows only the plan; the screen pays through a separate payment component
  (decision 2).
- **Secure flag on photo screens.** That's a screen setting (`SecureScreen`), not a component.

## The gallery

```
cd apps/mobile
flutter run -t lib/main_gallery.dart
```

- **Top bar:** one button switches the language and one switches text between 100% and 200%.
- **Content:** names, places and prices are samples.
- **Labels:** the gallery's own labels (component and state names) are in English on purpose. It's a developer tool,
  and the member app can't reach it.

Device screenshots from the `Second_Chapter` emulator (1080 × 2400) are in `docs/ui/gallery/`:
- `en-100.jpg`
- `te-100.jpg`
- `en-200.jpg`
- `te-200.jpg`

The 200% sheets end at ConfirmDialog. The goldens show PlanCard, LanguageSwitch and the steppers at 200%.

## Tests

All tests are in `apps/mobile/test/ui/`.

**Timezone:** screen goldens from slice E on show message and request times in local time. They were made in India
time, and CI runs `flutter test` with `TZ=Asia/Kolkata`. Run them the same way elsewhere: `TZ=Asia/Kolkata flutter test`.

| File | Checks |
| --- | --- |
| `tokens_test.dart` | AA contrast for every pair, the 16sp floor, body type, the two weights, button heights, reduced motion |
| `components_test.dart` | Each component's behaviour: callbacks, disabled and busy states, what the screen reader hears |
| `components_a11y_test.dart` | Every component, in English and Telugu, meets Flutter's tap-target, label and text-contrast guidelines. The gallery switches language and text size without errors. |
| `components_golden_test.dart` | 22 entries × 2 languages × 2 text sizes = 88 goldens in `test/ui/goldens/` |
| `flutter_test_config.dart` | Loads the real fonts for these tests only, and sets the golden rules |

**How goldens are compared:**
- Goldens are made on macOS and compared there exactly.
- Linux CI draws text slightly differently. There the goldens still render every component at both sizes, and fail
  on overflow or an exception, but the pixel comparison is skipped.
- After an intended visual change, run `flutter test --update-goldens test/ui/components_golden_test.dart` and look
  at the changed images before committing.

## Copy

- Built-in copy lives in the ARB files, like the rest of the app. Components take everything else from the screen
  as plain strings.
- The terms are fixed in the glossary, `apps/mobile/lib/l10n/glossary.md`.
- Every Telugu string added in the redesign is listed there as needing native review until a native speaker
  signs it off.
