# Play Store listing (draft, M9)

Status: **draft for the owner.** The name, the app id, prices and the reply-guarantee wording are still open
(see `docs/open-questions.md`). The Telugu text needs a review by a native speaker before it is published.
Play's limits are a 30-character title, an 80-character short description and a 4,000-character full
description.

## Basics

| Field | Value |
| --- | --- |
| App name | Second Chapter (working name, TODO(owner)) |
| Application id | `com.secondchapter.app`. This can never change after the first upload. TODO(owner): confirm. |
| Category | Dating. TODO(owner): Play also offers "Lifestyle"; matrimony apps use both. |
| Contact email | TODO(owner): a support address on the product domain |
| Privacy policy URL | `https://<site-domain>/privacy`. The draft page exists on the promo site; TODO(counsel): final text. |
| Account deletion URL | TODO(owner): Play requires a web link where people can ask for deletion without the app. See open questions. |
| Target audience | 18+ only. The app blocks under-18 sign-ups. |
| Ads | None |
| In-app purchases | Plus monthly ₹399 (auto-renew) and Plus week ₹99, GST included. Free for everyone during the pilot, so the first release sells nothing. **Before charging:** Play requires Google Play Billing for digital subscriptions; in India Razorpay may only be offered alongside it as a user choice (see open questions). |
| Languages | English (India), Telugu |

## English (en-IN)

**Short description (69 characters):**
> Second marriage, safely. Everyone you meet is verified free to marry.

**Full description:**

> Second Chapter is for people in India who are ready to marry again: divorced, widowed or legally
> separated.
>
> **Everyone is verified free to marry.** Before anyone appears to others, a real person on our team checks
> their divorce decree or death certificate. We delete the document right after the check. Only the result
> stays.
>
> **You decide what they see, and when.** Your profile opens one step at a time: a blurred photo, then a
> clear photo, then your name and number, then your full Chapter Card. Each step opens only when you both
> agree.
>
> **Made for a second marriage.** Your Chapter Card covers what matters this time: children and who they
> live with, your living arrangement, relocation and what you will not compromise on.
>
> **Honest by design.**
> - Only verified, recently active people are shown, with when they were last active and how often they
>   reply.
> - Chat with a match is always free.
> - Notifications come only from real people and real events.
> - Every like and request shows its status: sent, seen, accepted or expired.
> - Filters are strict. A search in your city stays in your state.
> - If we reject a photo or a document, we tell you why and how to appeal.
> - Delete your account and everything is gone within 24 hours.
>
> **Safety.** Report or block anyone from any screen. Messages asking for money, bank or UPI details are
> blocked early in a chat. Reports are reviewed by a person within 24 hours, and you see the outcome.
>
> Now open in Hyderabad and Visakhapatnam. Available in Telugu and English.

## Telugu (te-IN) (needs a native-speaker review)

**Short description:**
> రెండో వివాహం, సురక్షితంగా. మీరు కలిసే ప్రతి ఒక్కరూ వివాహానికి అర్హులని ధృవీకరించబడింది.

TODO(owner): this line is 87 characters, over the limit of 80. Ask the reviewer for a shorter line.

**Full description:**

> సెకండ్ చాప్టర్ మళ్లీ వివాహం చేసుకోవాలనుకునే వారి కోసం: విడాకులు తీసుకున్నవారు, జీవిత భాగస్వామిని
> కోల్పోయినవారు లేదా చట్టబద్ధంగా విడిగా ఉంటున్నవారు.
>
> **ప్రతి ఒక్కరూ వివాహానికి అర్హులని ధృవీకరించబడింది.** ఎవరైనా ఇతరులకు కనిపించే ముందు, మా బృందంలోని ఒక
> వ్యక్తి వారి విడాకుల డిక్రీ లేదా మరణ ధృవీకరణ పత్రాన్ని పరిశీలిస్తారు. పరిశీలన పూర్తయిన వెంటనే పత్రం
> తొలగించబడుతుంది. ఫలితం మాత్రమే ఉంటుంది.
>
> **ఏమి చూపించాలో, ఎప్పుడు చూపించాలో మీరే నిర్ణయిస్తారు.** మీ ప్రొఫైల్ ఒక్కో మెట్టుగా తెరుచుకుంటుంది:
> మసకబారిన ఫోటో, స్పష్టమైన ఫోటో, మీ పేరు మరియు నంబర్, ఆ తర్వాత పూర్తి చాప్టర్ కార్డ్. ఇద్దరూ
> అంగీకరించినప్పుడే ప్రతి మెట్టు తెరుచుకుంటుంది.
>
> **నిజాయితీగా.** ధృవీకరించబడిన, ఇటీవల యాక్టివ్‌గా ఉన్నవారు మాత్రమే కనిపిస్తారు. మ్యాచ్‌తో చాట్ ఎప్పుడూ
> ఉచితం. ఖాతా తొలగిస్తే 24 గంటల్లో అంతా తొలగించబడుతుంది.
>
> ఇప్పుడు హైదరాబాద్ మరియు విశాఖపట్నంలో. తెలుగు మరియు ఇంగ్లీషులో.

## Graphics

| Asset | Size | File |
| --- | --- | --- |
| App icon | 512 × 512 PNG | `assets/icon-512-placeholder.png` (**placeholder**) |
| Feature graphic | 1024 × 500 | `assets/feature-graphic-1024x500-placeholder.png` (**placeholder**) |
| Phone screenshots | 2 to 8 | TODO: take them from the staging build with demo accounts (never real members), in English and Telugu |

The launcher icon in the app is still Flutter's default. Replace it with the final icon when the artwork is
ready (TODO(owner): a designer, or the owner's choice).

## Before the first upload

1. The owner creates the upload key (see `apps/mobile/android/key.properties.example`) and keeps two
   offline copies. Turn on Play App Signing, so Google holds the app signing key.
2. Add the key as `android-release` environment secrets, then run the `release` workflow with target
   `android`.
3. Upload the `.aab` to **internal testing** first, for the 10-person dry run (`docs/ops/pilot-dry-run.md`).
4. Fill in the content rating questionnaire, the target audience (18+), Data safety
   (`docs/store/data-safety.md`) and the app access instructions. Reviewers need a test account: give them
   a staging-like demo number. TODO(owner): Play reviewers need a way to sign in without a real Indian SIM.
5. TODO(owner): check Play's current policy requirements for dating apps before you submit.
