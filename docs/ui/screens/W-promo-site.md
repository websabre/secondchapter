# W · Promo site

**Covers:** the one-page promo site with the waitlist (`apps/web`, Astro and Tailwind, Cloudflare Pages), and its
privacy page. This applies the app's design system (`docs/ui/design-system.md`, token set A "Teal and marigold") to
the web, so the site and the app look like one product.

**Presentation only.** It keeps:
- every section, fact and promise;
- the consent text, which comes from `packages/contracts`;
- the API contract, the CSP, the no-inline-script rule and the lazy Turnstile.

No new dependency. New and changed copy is marked "needs native review" in Telugu.

## Audit of the current site (before)

Screenshots: `W/before-desktop.png`, `W/before-phone.png`.

| # | Problem | Principle it breaks |
| --- | --- | --- |
| A1 | The colours are an older brown palette (`#8a3b12`), not the app's teal and marigold. The site and the app look like two products. | One product, one design system |
| A2 | The hero is text only. Nothing shows what the app is: the Chapter Card, the verified badge, the blurred photo. | Show, don't tell |
| A3 | "Android app coming soon" is drawn like a button (pill with a border) but does nothing when tapped. | An affordance must do what it looks like |
| A4 | The Reveal Ladder, the product's main privacy idea, is one paragraph. The four rungs aren't shown. | Explain the core idea plainly |
| A5 | Ten promises in a dense numbered list are hard to scan, especially at 200% text. | Easy to scan; large text |
| A6 | Form errors appear only in one line under the form. The field at fault isn't marked or focused, so a screen reader user hears the error but must search for the field. | Errors next to their cause |
| A7 | The city list shows both languages at once ("Choose your city / మీ నగరాన్ని ఎంచుకోండి"). The rest of the page follows the language button. | One language at a time |
| A8 | The error colour depends on a Tailwind class (`text-red-700`) added by `public/waitlist.js`, which Tailwind doesn't scan. It may not exist in the CSS at all, so errors could look like normal text. | Status never by colour alone, and reliably styled |
| A9 | The FAQ uses the browser's small triangle; the open and closed states are hard to tell apart. | Clear state |
| A10 | On a wide screen the join button is only in the hero; the header has none. | The main action within reach |
| A11 | The step titles carry their own numbers ("1. Show who you are"), so the number can't be styled as a step marker. | Structure in markup, not text |
| A12 | The favicon is brown. | A1 |

Already good, and kept:
- large base text;
- 48 px targets;
- a visible focus ring;
- no cookies or tracking;
- a strict CSP;
- the language saved on the device;
- Telugu line height;
- the skip link;
- system fonts.

## Behaviour and content changes

| # | Change | Why |
| --- | --- | --- |
| W-1 | **Tokens:** the app's colours, radii and spacing go into Tailwind's `@theme` (`src/styles/global.css`), with the same names (`bg`, `surface`, `ink`, `ink-muted`, `primary`, `primary-container`, `accent`…). Marigold is used only for the verified badge, as in the app. | A1, A12 |
| W-2 | **Hero:** the text sits on the left. On the right is a drawing of a Chapter Card: a blurred photo, "Marital status verified", and grey lines for the details. It's decorative and hidden from screen readers, and shows no real or invented person. Under the buttons are three short facts with icons. | A2 |
| W-3 | **"Android app coming soon"** becomes plain text with a phone icon, not a pill. | A3 |
| W-4 | **The Reveal Ladder:** the privacy section shows the four rungs as numbered steps: blurred photo, clear photo, last name and phone number, then the full Chapter Card. Each "opens only when you both say yes". The two other privacy facts follow as icon lines. | A4; product idea 3 |
| W-5 | **Ten promises** become a grid of short cards, each with a check icon: one column on a phone, two on a wide screen. | A5 |
| W-6 | **Form errors:** the field at fault gets `aria-invalid` and keyboard focus, and the message shows in a banner (error, success or sending) styled by `data-state`, with an icon and words. | A6, A8 |
| W-7 | **City list** in the page's language only. The language button also switches the option texts. | A7 |
| W-8 | **FAQ:** a chevron that turns when a question opens, a full-width tap area, and the open item outlined. Under "reduce motion" it doesn't animate. | A9 |
| W-9 | **Header:** wordmark with the mark, the language button with an icon, and on wide screens a **Join the waitlist** link. | A10 |
| W-10 | **Steps:** the number moves out of the title into a teal circle. The `how.*.title` strings lose their "1. " prefixes. | A11 |
| W-11 | **Problems** become three short cards with icons, under the heading "Why another matchmaking service?". | Scan |
| W-12 | **WhatsApp share** gets a share icon. It isn't WhatsApp's logo, which is a trademark. | Clarity |
| W-13 | **Favicon** in teal. The privacy page uses the same tokens. | A12 |

## Sections (top to bottom)

1. **Header:** "Second Chapter" with the mark; on wide screens, Join the waitlist; the language button.
2. **Hero** (`#hero`):
   - eyebrow "Hyderabad · Visakhapatnam";
   - title and body (unchanged);
   - **Join the waitlist**;
   - "Android app coming soon" (`#app-badge`);
   - three facts: "Every member verified free to marry" · "Chat is free once you both say yes" · "Your data stays in India";
   - the drawn Chapter Card (wide screens beside the text, phones under it).
3. **Why another matchmaking service?** (`#problem`): three cards.
4. **How we check everyone is free to marry** (`#how`): three numbered steps.
5. **Your privacy, step by step** (`#privacy`):
   - the ladder: 1 "A blurred photo", 2 "Your clear photo", 3 "Last name and phone number", 4 "Your full Chapter Card";
   - the line "Each step opens only when you both say yes, and either of you can close it again.";
   - then the document and India facts.
6. **Our ten promises** (`#charter`): a grid of cards. It moves after privacy so the page reads: problem, how, privacy, promises.
7. **Questions** (`#faq`).
8. **Join the waitlist** (`#waitlist`): the form, its status banner, and Share on WhatsApp.
9. **Footer:** privacy policy, contact, working-name note.

## New and changed strings

| Key | English | Telugu (needs native review) |
| --- | --- | --- |
| `hero.fact.verified` | Every member verified free to marry | ప్రతి సభ్యుడు వివాహానికి అర్హుడని ధృవీకరణ |
| `hero.fact.chat` | Chat is free once you both say yes | మీరిద్దరూ అంగీకరించాక చాట్ ఉచితం |
| `hero.fact.india` | Your data stays in India | మీ సమాచారం భారతదేశంలోనే ఉంటుంది |
| `card.verified` | Marital status verified | వైవాహిక స్థితి ధృవీకరించబడింది |
| `ladder.1` | A blurred photo | అస్పష్టమైన ఫోటో |
| `ladder.2` | Your clear photo | మీ స్పష్టమైన ఫోటో |
| `ladder.3` | Last name and phone number | ఇంటి పేరు, ఫోన్ నంబర్ |
| `ladder.4` | Your full Chapter Card | మీ పూర్తి Chapter Card |
| `ladder.rule` | Each step opens only when you both say yes, and either of you can close it again. | మీరిద్దరూ అంగీకరించినప్పుడే ప్రతి దశ తెరుచుకుంటుంది. మీలో ఎవరైనా దాన్ని మళ్లీ మూసివేయవచ్చు. |
| `how.1.title` | Show who you are (was "1. Show who you are") | మీరెవరో చూపండి |
| `how.2.title` | Share one document | ఒక పత్రాన్ని పంచుకోండి |
| `how.3.title` | A person checks it, then we delete it | ఒక వ్యక్తి పరిశీలిస్తారు, తర్వాత మేము దాన్ని తొలగిస్తాం |

`privacy.1` (the ladder paragraph) is replaced by the ladder and `ladder.rule`. The fact it stated stays.

## Accessibility

- The colour pairs are the app's, and every pair is checked for WCAG AA by a new test (`tests/tokens.test.mjs`).
- Targets are at least 48 px. The focus ring is visible on every control.
- The drawings are `aria-hidden`; every fact in them is also in the text.
- Status banners are a live region and carry an icon and words.
- At 200% zoom nothing overlaps, and the grids fall back to one column.
- No motion except the chevron, and none under "reduce motion".

## Tests

`tests/build.test.mjs`, extended:
- the old brown is gone;
- the Reveal Ladder has four rungs;
- the city options carry both languages for the switch;
- no `style=` attribute, which the CSP would block;
- every SVG is `aria-hidden`;
- the step titles carry no number.

`tests/tokens.test.mjs` (new): the contrast of every web colour pair.

The existing tests stay: sections, both languages, consent text, labels, captcha, share card, CSP and the privacy
page.

## Screenshots

In `W/`, taken with headless Chrome from `astro preview`:

| File | What it shows |
| --- | --- |
| `before-desktop.png`, `before-phone.png` | The site before this slice (the phone shot is cropped by Chrome's minimum window width) |
| `after-desktop-en.png`, `after-desktop-te.png` | The whole page at 1366 px, English and Telugu |
| `after-phone-en.png`, `after-phone-te.png` | The whole page at 390 px, English and Telugu |
| `after-phone-en-200.png` | 390 px at 200% zoom: one column, nothing cut off |
| `after-phone-form-error.png` | Join tapped with an empty form: red banner with icon, the name field focused and marked invalid |

## Run check (2026-12-06)

Found and fixed while running it:
- **Invisible button text.** The hero and header join links were teal on teal: an unlayered `a { color }` rule beat
  Tailwind's utilities. The rule now sits in `@layer base`, and a test checks that it stays there.
- **Sideways scrolling at 200%.** The long hero title and the card drawing pushed the page 206 px wide. Headings now
  break long words (`break-words`), and the hero and `main` clip horizontal overflow.

Checked by eye: the city list and the join button switch language with the page; the Telugu glyphs have room
(no clipped matras); the verified badge is the only marigold on the page.

## Demo script

1. `cd apps/web && npm run build && npx astro preview`, then open http://localhost:4321.
2. Compare the colours with the app: teal buttons, marigold only on the verified badge.
3. Tap **తెలుగు**: every text, including the city list, switches to Telugu. Reload: it stays Telugu.
4. Scroll to "Your privacy, step by step": four rungs, then the rule that each opens only when you both say yes.
5. Open a question: the chevron turns and the item is outlined.
6. In the form, tap **Join the waitlist** with nothing filled in: "Please enter your name." in a red banner with an
   icon, and the name field is focused and marked invalid.
7. Fill it in with the local API running: "Thank you. You are on the list…" in a green banner.
8. Zoom the browser to 200%: everything reflows to one column, nothing overlaps.
