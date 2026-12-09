Second Chapter: implementation spec
Nov 30, 2026 · @Sandeep Kothapalli
Scope, personas and release plan
This spec turns the validation doc into buildable requirements. Anything marked MVP ships in the pilot; Later is deliberately deferred. Requirement IDs (FR-xx) are for tracking in your backlog tool. The tech stack and deployment follow the project brief (Flutter, ASP.NET Core, PostgreSQL, hosted on Railway in Singapore since 2026-12-09); where this spec mentions infrastructure, the brief wins.
Personas.
• Widowed in their 50s or 60s. Wants companionship, low tech confidence, often helped by a son or daughter. Needs large text, few steps and a family helper later.
• Divorced woman in her 30s with a child. Worried about privacy, fake profiles and being judged. Needs control over who sees her photo and her child details.
• Divorced man in his 30s or 40s. Tired of paying for replies that never come. Needs proof that profiles are real and chat that works.
• Reviewer (internal). Checks verification documents quickly and consistently, with an audit trail.
Release plan.
Release
Contents
Exit gate
Phase 0 (weeks 1 to 6)
Concierge test: waitlist site, manual verification and matching by your team, no app
Enough verified sign-ups and responses to justify building (Gate A)
Phase 1 MVP (weeks 7 to 20)
Android and iOS apps, admin console, Clear-to-Match, Chapter Card, curated discovery, Reveal Ladder, free chat, one paid plan
Pilot health in Hyderabad and Visakhapatnam (Gate B)
Phase 2 (months 6 to 9)
Slow Start, Circle, Hindi, automated reply guarantee (iOS moved into the MVP, owner 2026-12-06)
Retention and conversion targets (Gate C)
Phase 3 (month 10 on)
More cities and languages, NRI track, e-Courts lookup
Not planned in detail yet
Timings are indicative and depend on team size.
Functional requirements
ID
Module
Requirement
Acceptance criteria
Phase
FR-01
Sign-up
Phone OTP login, WhatsApp first with SMS fallback and optional Truecaller one-tap on Android; JWT with rotating refresh tokens; biometric or passkey unlock after first login; 18+ age gate; consent screens
A user can sign in in under 60 seconds; failed OTP offers resend and a fallback channel; under-18 sign-up is blocked; OTP is stored only as a hash with 5-minute expiry, 5 attempts, and rate limits by phone, device and IP
MVP
FR-02
Sign-up
Gender, name and date of birth set only by the user, editable with checks
No auto-set gender; edits are logged and re-verified when they change identity data
MVP
FR-03
Languages
Telugu and English UI; strings externalised
A user can switch language at any time without losing state; Hindi addable by adding a string file
MVP
FR-10
Clear-to-Match
ID check and selfie liveness
Failed selfie check offers retry and human review
MVP
FR-11
Clear-to-Match
Upload a decree or death certificate
Files are stored privately, encrypted, and visible only to reviewers
MVP
FR-12
Clear-to-Match
Reviewer queue with approve, reject (with reason) and request-more-info
Every decision is audited; a rejection shows the user a reason and an appeal path
MVP
FR-13
Clear-to-Match
Delete the document after review
Document removed within the retention window; only outcome and audit record remain
MVP
FR-14
Clear-to-Match
Badge on profile; revoke on report
Badge visible to matches; revoked status hides the profile until re-review
MVP
FR-20
Chapter Card
Structured fields for status, children and custody, living arrangement, obligations in ranges, relocation, non-negotiables, one free-text line
Required fields enforced; sensitive fields respect Reveal Ladder visibility
MVP
FR-30
Discovery
Curated daily matches with strict filters for city, radius, age band, language, children, optional community
A small-city search never returns another state; age band is honoured
MVP
FR-31
Discovery
Only profiles active in the last 14 days; show last-active and reply rate
Dormant profiles are hidden automatically
MVP
FR-40
Reveal Ladder
Four rungs (blurred photo, clear photo, last name and phone, full Chapter Card), each opened by mutual consent
A rung opens only when both sides accept; either side can close it again
MVP
FR-41
Reveal Ladder
Screenshot blocking on photos where the OS allows
Android secure flag set on photo screens
MVP
FR-50
Chat
Free text chat with every mutual match
No paywall on chat; money-request and off-platform-handle warnings
MVP
FR-51
Requests
Tracker for likes, messages and number requests with status and history
Status shows sent, seen, accepted or expired; history lists all contacts
MVP
FR-52
Notifications
Alerts only for real events from live members
Every alert opens a matching item in the app
MVP
FR-60
Safety
Scam-pattern flags (links, UPI or bank details, Telegram or Instagram handles, investment talk); report and block
Reporter sees an outcome within 24 hours
MVP
FR-61
Profile review
Photo and bio moderation with reason and appeal
A rejected item shows its reason and how to fix or appeal
MVP
FR-70
Account
One-tap delete of account and photos, plus a pause option
Deletion completes within 24 hours with a confirmation message
MVP
FR-80
Payments
Free tier, one paid plan and a one-week plan; UPI and cards; one-tap cancel
Plan screen shows price, unlocks and the number of live matching profiles before payment
MVP
FR-81
Payments
Reply guarantee, handled by hand in the pilot
Paying members with no reply in 14 days get an extension or refund
MVP
FR-90
Support
In-app support with ticket number and a stated response time
Unanswered tickets escalate to a named owner
MVP
FR-100
Admin
Verification queue, reports, user lookup, refund tools, audit log
Every admin login and action is recorded with user and time; role-based access (reviewer sees only the verification queue; support; admin); staff sign in with email, password and mandatory TOTP
MVP
FR-110
Slow Start
21-day guided prompts for matched pairs, pause and resume
Pairs can pause without penalty
Later
FR-111
Circle
Invite a family or friend co-pilot with a user-chosen summary
The co-pilot sees only what the member chooses
Later
FR-112
Verification
Annual re-verification; e-Courts lookup where a case number exists
Expired badges prompt re-verification
Later
FR-113
Platform
Voice and video with masked numbers (the iOS app moved into the MVP on 2026-12-06: see docs/ios.md)
Later
Architecture and tech stack
This section matches the project brief. It is the reference for the implementation prompt.
Layer
Choice
Notes
Mobile app
Flutter (Dart), Android and iOS (iPhone) from one codebase
Localisation from day one (Telugu, English, Hindi-ready); protected photo screens (Android secure flag; on iOS, hidden in the app switcher and covered while recording); SMS autofill for codes. iOS details: docs/ios.md
Promo site
Astro with Tailwind, static, one page
Hosted on Cloudflare Pages; waitlist form posts to the API, protected by Cloudflare Turnstile
Backend
ASP.NET Core (current LTS) modular monolith
Clean Architecture; CQRS only where useful; REST under /v1 with OpenAPI
Database
PostgreSQL via EF Core and Npgsql
Point-in-time recovery through WAL archiving or a managed Postgres in India
Cache and limits
Redis or Valkey
Sessions, OTP throttling, SignalR backplane, daily-match cache
Files
S3-compatible private storage
Garage or MinIO self-hosted, or the provider's object storage; lifecycle rules delete verification documents; check MinIO's licence terms first
Real-time chat
SignalR
Redis backplane for scale-out
Jobs and queues
Hangfire, with RabbitMQ later if needed
Verification tasks, notifications, retention and deletion jobs
OTP and login
IOtpSender interface with WhatsApp and SMS implementations
Provider chosen at MVP start; DLT and Meta business verification are prerequisites for production
Document and AI
OCR or Document Intelligence for decrees and certificates; an LLM for profile moderation and conversation prompts
A human reviewer always decides verification
Payments
Razorpay
UPI, cards, subscriptions, webhooks with idempotency
Admin console
Blazor Server in its own container
Runs on the private network and calls the API's admin endpoints internally; those endpoints are never exposed through the public proxy. Own subdomain behind staff login (ASP.NET Core Identity, email + password + mandatory TOTP, no self-registration, lockout, short sessions; roles reviewer, support, admin). Optional IP allowlist or Tailscale; Cloudflare Access possible later
Deploy and ops
Docker images on GHCR, Railway, GitHub Actions with the Railway CLI
One Railway project with environments staging and production, region Singapore (owner decision 2026-12-09; replaces Coolify on an India-region VPS; docs/railway.md). Migrations run as the API's pre-deploy command; the API runs as one replica. Offsite encrypted backups at a provider other than Railway; Uptime Kuma or a hosted check outside Railway, plus hosted Sentry (EU region, PII scrubbed in-app; GlitchTip as fallback)
What this replaces. Earlier drafts named Azure services (Azure SQL, Cache for Redis, Blob Storage, Service Bus, Web PubSub, Key Vault, Monitor). They are no longer part of the plan; the equivalents above are used instead. Because everything runs in containers with standard Postgres and S3-compatible storage, moving to a larger cloud later does not need a rewrite.
Data location. Production data is hosted in Singapore (Railway; owner decision 2026-12-09, replacing the India default). Counsel confirms the DPDP position for sensitive documents and words the public statement of where data is kept.
Data model, APIs and state machines
Main entities. Names are suggestions for the first PostgreSQL schema.
Entity
Key fields
Notes
User
id, phone, status, language, created_at, last_active_at
Phone is unique; status is active, paused or deleted
Profile
user_id, name, dob, gender, city, photos, bio, moderation_status
Gender and dob are set only by the user
ChapterCard
user_id, marital_status, children, custody, living_arrangement, obligations_range, relocation, non_negotiables, note
Each field has a reveal rung
Verification
id, user_id, type, status, reviewer_id, reason, document_ref, decided_at, deleted_at
Document reference is cleared after review; the record stays
Match
id, user_a, user_b, state, created_at
State machine below
RevealGrant
match_id, rung, granted_by_a, granted_by_b, opened_at
Both flags required to open a rung
Message
id, match_id, sender_id, body, sent_at, flags
Body encrypted at rest
Request
id, from_user, to_user, kind, status, created_at
Kinds: like, message, number request
Subscription
id, user_id, plan, status, started_at, ends_at, payment_ref
Reply guarantee check uses started_at and message data
Report
id, reporter_id, target_id, reason, outcome, resolved_at
Reporter sees outcome
AuditLog
id, actor, action, target, at
Append-only
State machines.
• Verification: not started, then submitted, then in review, then approved or rejected. Rejected can go to appealed, then back to in review. Approved can be revoked by a report or expiry.
• Match: suggested, then liked by one side, then mutual, then chatting, then closed or blocked. Closing is allowed at any time by either side.
• Reveal rung: closed, then requested by one side, then open when the other accepts, and back to closed if either side withdraws.
• Request: sent, seen, accepted, declined or expired.
API surface (REST, versioned under /v1).
• Auth: request OTP, verify OTP, refresh token, log out, delete account.
• Profile: get and update profile and Chapter Card, upload photo, set privacy per field.
• Verification: start, upload document, get status, appeal. Admin side: queue, decide, request more info.
• Discovery: today's matches, filters, like or pass.
• Matches and reveal: list matches, request or accept a rung, close a rung, block.
• Chat: list messages, send message; real-time over SignalR (WebSockets) with a Redis backplane.
• Requests: list with statuses, send number request.
• Billing: list plans, create order, payment webhook, cancel.
• Safety and support: report, support ticket create and list.
• Waitlist: public endpoint used by the single-page site, rate-limited and captcha-protected.
Use idempotency keys on payment and message-send calls, paginate every list, and return stable error codes the app can translate.
Non-functional requirements, security and delivery
Area
Requirement
Performance
First screen interactive in under 3 seconds on a mid-range Android phone on 4G; API p95 under 400 ms for reads
Availability
Target 99.5% in the pilot; nightly encrypted backups to an offsite bucket at another provider plus WAL archiving for point-in-time restore, and a monthly restore test
Devices
Android 8 and above first; large-text and screen-reader support for older users
Accessibility
Text scales to at least 200%, strong contrast, simple one-task screens
Security
TLS everywhere; secrets in Railway service variables (Vault or SOPS later) and never in Git; private object-storage buckets; no public database port (the Postgres TCP proxy only during a restore); public networking only on the API's public port and, if chosen, the admin; documents encrypted and reachable only by reviewers; role-based admin access with audit log; rate limits on OTP and chat
Privacy and DPDP
Consent screens and purpose limits; retention windows for documents and deleted accounts; data hosted in Singapore, stated truthfully to members; breach-response runbook; confirm obligations with counsel
Abuse control
Spam and scam flags, reporting, block, device and phone reputation checks
Observability
Structured logs and traces with Grafana, Prometheus and Loki or Uptime Kuma, plus Sentry; alerts on OTP failures, payment failures, queue backlog and a full disk
Testing
Unit tests for domain rules, API tests for each module, an end-to-end checklist for login, message history and photo upload before every release
Analytics
Event funnel from waitlist to sign-up, verification, first match, first message and payment; no document content in analytics
Environments. Local, staging and production, with separate databases and keys. Builds run in GitHub Actions, which push Docker images and redeploy the Railway services through the Railway API (`infra/scripts/railway-deploy.sh`); staging is a second Railway environment. Staging is created in M0; a small production server is created in M1 (the waitlist collects phone numbers), with backups on from day one and full hardening in M8. Use feature flags for paid features and the reply guarantee.
Initial backlog order.
1.  M0: project setup, CI, the three environments and deployment to staging (Coolify at the time; Railway since 2026-12-09).
2.  M1: single-page promo site, waitlist endpoint and admin export (supports the Phase 0 concierge test; pause here for Gate A).
3.  M2: phone OTP login (WhatsApp first, SMS fallback), tokens, age gate, consent and language switch.
4.  M3: Clear-to-Match flow and the admin reviewer queue.
5.  M4: profile, Chapter Card and photo and bio moderation.
6.  M5: discovery, strict filters, matches, the Reveal Ladder and the request tracker.
7.  M6: chat, notifications, safety, reporting and support.
8.  M7: payments, plan screen and manual reply guarantee.
9.  M8: account control, hardening, DPDP checks, backup and restore drill.
10.  M9: pilot launch, monitoring and operations runbook.
Open questions. Final app name and trademark; retention period for rejected documents; how reviewers are trained and audited; whether women get free Plus during the pilot; the reply guarantee wording; and the reply-rate threshold for hiding profiles.