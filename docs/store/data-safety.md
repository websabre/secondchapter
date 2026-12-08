# Play Data safety form (draft, M9)

Status: **draft from the code as of M9, for counsel and the owner to confirm.** Owner rule (2026-12-05):
declare conservatively; when in doubt, declare it. It must match the privacy policy. Update it whenever a feature adds or changes data. Play's categories are used below.

## Overview answers

| Question | Draft answer | Why |
| --- | --- | --- |
| Does the app collect or share any of the required user data types? | Yes (collects) | See the table below |
| Is all collected data encrypted in transit? | Yes | TLS at the proxy for the API and the site; the app uses https URLs only in staging and production |
| Can people ask for their data to be deleted? | Yes | In the app (Me, then Delete account): done within 24 hours. Payment records are kept for accounting, detached from the person; Play allows keeping data for legal reasons, and the privacy page says so. A web request route is still TODO (open questions). |
| Data shared with third parties | None, as Play defines sharing (TODO(counsel)) | Our processors act for us: hosting, object storage, the WhatsApp and SMS OTP provider, Razorpay, Sentry, the ID check provider. Other members see only what the member reveals, by their own action. |

## Data collected

| Play category | Data type | Collected | Optional? | Purpose (Play terms) | Notes |
| --- | --- | --- | --- | --- | --- |
| Personal info | Name | Yes | Required | Account management, app functionality | Set only by the member |
| Personal info | Phone number | Yes | Required | Account management, fraud prevention | Identity; never sent to analytics, Sentry or LLM logs |
| Personal info | Other info | Yes | Required | App functionality | Gender, date of birth, marital status, children, living arrangement, city, languages |
| Personal info | Race and ethnicity | Yes, if given | **Optional** | App functionality (filter) | "Community" is optional, but it can reveal ethnicity, so it is declared here. |
| Personal info | Political or religious beliefs | Yes, if given | **Optional** | App functionality (filter) | The same "community" field: it can reveal religion, so it is declared under both. |
| Photos and videos | Photos | Yes | Required for a visible profile | App functionality | EXIF and GPS removed; stored encrypted. Also the selfie and ID photo for the identity check (added 2026-12-08, iOS-4 review; TODO(counsel): Play may also want this under biometric or sensitive data, as the Apple label does) |
| Files and docs | Files and docs | Yes | Required for verification | Fraud prevention, safety | Decree or death certificate; encrypted, seen only by reviewers, **deleted after review** |
| Messages | Other in-app messages | Yes | n/a | App functionality | Encrypted at rest; never sent to Sentry |
| Financial info | Purchase history | Yes | Only if they buy | App functionality, account management | Plan, amount, status. Card and UPI details stay with Razorpay. Kept after deletion for accounting, with no link to the person. |
| App activity | App interactions | Yes | n/a | App functionality, analytics | Likes, passes, matches, reveal steps. The funnel stores only daily counts with no id. |
| App activity | Other user-generated content | Yes | n/a | App functionality | Chapter Card text, reports, support tickets, feedback (anonymous unless the member opts in) |
| Device or other IDs | Device or other IDs | Yes | Required | Fraud prevention, security | A random id made at install for rate limiting and sign-in sessions; no hardware id |
| App info and performance | Crash logs, diagnostics | **Not yet** | n/a | n/a | Sentry for Flutter is not in the app yet (TODO from M6). When it ships, declare Crash logs and Diagnostics (Analytics, App functionality), and note that they are processed in the EU (outside India). |
| Location | Approximate or precise | **No** | n/a | n/a | City is chosen by the member. No GPS is used, and photo GPS is removed. |
| Audio, contacts, calendar, health, web history | n/a | No | n/a | n/a | |

## Not collected, by design

Caste, immigration status, income figures (obligations are ranges), contacts, call logs, SMS content (codes are filled in through the
keyboard's one-time-code autofill), and advertising ids.

## Security section

- Data is encrypted in transit.
- Verification documents, photos and messages are also encrypted at rest.
- Account deletion: in the app; the web route is TODO.
- Independent security review: no. TODO(owner): decide whether to commission one before a public launch.
