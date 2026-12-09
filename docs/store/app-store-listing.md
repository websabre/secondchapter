# App Store listing (draft, slice iOS-4)

Status: **draft for the owner.** It follows the Play listing (`listing.md`) so both stores say the same thing. The
name, prices and review sign-in are still open (`docs/open-questions.md`, "Raised by the iOS app"). The Telugu
text needs a native speaker's review. Apple's limits: name and subtitle 30 characters each, promotional text 170,
description 4,000, keywords 100.

## App information (App Store Connect)

| Field | Value |
| --- | --- |
| Name | Second Chapter (working name, TODO(owner)) |
| Subtitle (29 characters) | Second marriage, verified |
| Bundle ID | `com.secondchapter.app`. It can never change after the first upload |
| SKU | `second-chapter-ios` (internal; any unique text) |
| Primary language | English (India) if offered, otherwise English (U.K.). TODO(owner): check the list in App Store Connect |
| Localisations | Telugu, if App Store Connect offers it for listings; otherwise the description carries a Telugu paragraph. TODO(owner): check |
| Category | Primary: Lifestyle. Secondary: Social Networking. The App Store has no "Dating" category. TODO(owner) |
| Age rating | Fill in Apple's questionnaire honestly. The app is for adults 18+ and blocks under-18 sign-ups, so choose the 18+ result if the questionnaire offers it. TODO(owner) |
| Price | Free, with in-app purchases |
| Availability | India only for the pilot |
| Devices | iPhone only. In Pricing and Availability, turn off "Make this app available" on Mac (Apple silicon) and Apple Vision Pro: the app is not designed for them |
| Support URL | TODO(owner): `https://<site-domain>/` with a support address on it |
| Marketing URL | `https://<site-domain>/` |
| Privacy policy URL | `https://<site-domain>/privacy`. The draft page exists; TODO(counsel): final text |
| Copyright | TODO(owner): "2026 <legal entity name>" |

## Text (English)

**Promotional text (122 characters; can change without a new build):**
> Free during the pilot in Hyderabad and Visakhapatnam. Everyone you meet is verified free to marry. Chat with matches is free.

**Keywords (95 characters; commas, no spaces):**
> second marriage,remarriage,divorced,widow,widower,matrimony,telugu,hyderabad,vizag,verified,match

**Description:** the Play full description (`listing.md`, English), unchanged, with this paragraph added before the
last one:

> **Plus, through Apple.** Plus gives you more suggestions each day and our reply guarantee. On iPhone you buy it
> through Apple: it is charged to your Apple ID, renews each month until you stop it in your Apple subscriptions,
> and Apple handles refunds. Plus week never renews. Chat with your matches is always free.

Leave the Plus paragraph out while Plus is free for everyone (pilot): the listing must not describe a purchase the
app does not offer.

## In-app purchases

Create these before turning `APPLE_IAP_ENABLED` on (`docs/billing/apple-iap.md`). The IDs are the ones in
`infra/env/local.env.example` and `infra/railway/api.env.example`; change them together.

| Reference name | Product ID | Type | Duration | Price |
| --- | --- | --- | --- | --- |
| Plus monthly | `com.secondchapter.app.plus.month` | Auto-renewable subscription, group "Plus" | 1 month | TODO(owner): the App Store price point nearest ₹399 |
| Plus week | `com.secondchapter.app.plus.week` | Non-renewing subscription | 7 days (our server counts them) | TODO(owner): the price point nearest ₹99 |

Each needs a display name and description (English and Telugu), and a review screenshot of the plan screen. Apple's
subscriptions need the Paid Apps agreement, bank account and tax forms in App Store Connect first.

## App Review

| Item | Value |
| --- | --- |
| Sign-in information | TODO(owner): a review-only phone number with a fixed code (open question). Without it, reviewers cannot get past sign-in and will reject the build |
| Notes | "Second Chapter is a matchmaking app for adults in India who are divorced, widowed or separated. Sign-in uses a one-time code sent by WhatsApp or SMS to an Indian number; use the review account above. Profiles appear only after a person on our team checks a marital-status document; the review account is already verified. Plus is free for everyone during the pilot, so no purchase is offered." (Drop the last sentence once Plus is on sale.) |
| Account deletion | In the app: Me, then Delete my account (Apple requires deletion inside the app) |
| Export compliance | Answered in the build: `ITSAppUsesNonExemptEncryption = NO` |
| Privacy label | `docs/store/app-privacy.md` |

## Screenshots

TODO: take them from a staging build with demo accounts (never real members), in English and Telugu, at the
iPhone sizes App Store Connect asks for. The photo screens hide themselves during recording, so use the
simulator's own screenshot (`xcrun simctl io booted screenshot`), not a screen recording.

## Icon

`apps/mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/AppIcon-1024.png` is the Play placeholder
(`assets/icon-512-placeholder.png`), enlarged, with no transparency. Replace both with the final artwork
(TODO(owner)); App Store Connect takes the icon from the build.
