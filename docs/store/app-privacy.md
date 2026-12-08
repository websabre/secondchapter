# App Store privacy label (draft, slice iOS-4)

Status: **draft from the code as of iOS-3, for counsel and the owner to confirm.** It is the Apple version of
`data-safety.md` and follows the same owner rule (2026-12-05): declare conservatively; when in doubt, declare it. It
must match the privacy policy and the app's privacy manifest (`apps/mobile/ios/Runner/PrivacyInfo.xcprivacy`):
change all three together.

## Overview answers

| Question | Answer | Why |
| --- | --- | --- |
| Do you or your partners collect data from this app? | Yes | See below |
| Is data used to track people (across other companies' apps and websites)? | **No** | No ads, no advertising ID, no data brokers. No App Tracking Transparency prompt is needed |
| Linked to the person? | Yes, for everything below | It is all tied to the account. The analytics funnel keeps only daily counts with no ID, so it adds no row |

## Data collected (all linked to the person, none used for tracking)

| Apple category | Apple data type | Purpose (Apple's terms) | What it is in Second Chapter |
| --- | --- | --- | --- |
| Contact Info | Name | App Functionality | The member's name, set only by them |
| Contact Info | Phone Number | App Functionality | The account identity; used for sign-in codes and fraud prevention. Never sent to analytics, Sentry or LLM logs |
| Sensitive Info | Sensitive Info | App Functionality | Optional "community" (it can reveal religion or ethnicity), and the selfie compared with an ID photo in the identity check (biometric). TODO(counsel): confirm both belong here |
| User Content | Photos or Videos | App Functionality | Profile photos; the selfie and ID photo for the identity check. EXIF and GPS removed; stored encrypted |
| User Content | Emails or Text Messages | App Functionality | Chat messages between matches; encrypted at rest |
| User Content | Customer Support | App Functionality | Support tickets and report details |
| User Content | Other User Content | App Functionality | Chapter Card text, feedback, the verification document (decree or death certificate; deleted after review) |
| Purchases | Purchase History | App Functionality | Plan, amount, status. Card, UPI and Apple ID payment details stay with Razorpay or Apple |
| Identifiers | User ID | App Functionality | The account ID |
| Identifiers | Device ID | App Functionality | A random ID made at install, for rate limits and sessions. Not a hardware or advertising ID; declared to be safe |
| Usage Data | Product Interaction | App Functionality, Analytics | Likes, passes, matches, reveal steps |
| Other Data | Other Data Types | App Functionality | Date of birth, gender, marital status, children, living arrangement, city, languages |

## Not collected

- **Location:** the member picks a city; no GPS is used, and photo GPS is removed.
- **Diagnostics:** the app has no crash reporter yet. When Sentry for Flutter ships (TODO from M6), add Crash Data
  and Performance Data (App Functionality), and say in the privacy policy that they are processed in the EU.
- **Contacts, health, financial info, browsing and search history, audio:** none.
- **By design:** caste, immigration status, income figures (obligations are ranges), advertising IDs.

## Where to enter it

App Store Connect, the app, App Privacy. Apple shows it on the App Store page before anyone installs. The privacy
policy URL (`https://<site-domain>/privacy`) goes on the same page.
