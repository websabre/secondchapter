# Open questions

Items that block or shape upcoming milestones. Resolved items move to the bottom with
the date and decision.

## Raised by the move to Railway, 2026-12-09

Owner decision 2026-12-09: Railway, region Singapore, replacing Coolify on an India-region VPS (`docs/railway.md`).

- [ ] **Railway plan.** Private GHCR images need the Pro plan; the account is on Hobby. Upgrade, or make the three
      images public (`docs/railway.md` section 7 step 1). Blocks staging.
- [ ] **Public copy says the data stays in India** (promo site hero fact, `/privacy`). False once production is in
      Singapore. Counsel words the new statement; then change the copy in English and Telugu (go-live B6).
      Blocks production.
- [ ] **Counsel: DPDP and the transfer to Singapore**, verification documents included; and Railway's data
      processing terms (sub-processors, breach notice, deletion on account closure).
- [ ] **Admin access on Railway:** public `admin.<domain>` behind sign-in, the same plus Cloudflare Access, or no
      public domain with Tailscale (`docs/railway.md` section 6). Supersedes the 2026-12-02 Tailscale decision,
      which was made for Coolify.
- [x] **Offsite backup provider:** Cloudflare R2 (owner, 2026-12-10). One bucket per environment,
      `secondchapter-backups-staging` and `secondchapter-backups-production`, location hint Asia-Pacific. R2 does
      not promise India; counsel to note where the backup copy lives.
- [ ] **WAL archiving / point-in-time restore** on Railway's Postgres: what Railway offers, or a custom Postgres
      image with WAL-G (`docs/ops/backup-restore.md`).
- [ ] **[Verify] list** in `docs/railway.md`. Check each item on staging and correct the doc:
      - the public domain target port;
      - IPv6 private networking from the admin to `api.railway.internal:8081`;
      - the Postgres template version (17) and its variable names;
      - the Valkey start command;
      - `X-Forwarded-For` giving real client IPs;
      - whether redeploying the cron service runs a backup;
      - whether the raw variable editor strips comments;
      - sticky sessions.
- [ ] Staging was built on 2026-12-09 (`docs/railway.md`, "Staging as built"). Still to do there:
      - set the admin seed email and password;
      - ~~create the age key~~ (done 2026-12-10); create the R2 bucket and its token, then the backup cron schedule;
      - ~~add `RAILWAY_TOKEN` and `STAGING_API_URL` to the GitHub `staging` environment~~ (done 2026-12-09).
- [ ] Confirm the Railway CLI licence (used by hand only; the workflows no longer run it).

## Blocking M0 (owner actions)

- [x] ~~Server provider: two quotes (DigitalOcean Bangalore, AWS Hyderabad)~~ Replaced by Railway, 2026-12-09.
- [ ] Create the Railway project and the staging environment (`docs/railway.md`).
- [x] Create the GitHub repo (pushed 2026-12-06). CI reaches GHCR with `GITHUB_TOKEN` and Railway with a project
      token.
- [ ] Domain and DNS (API, admin and site subdomains) — final name and trademark are
      still open.
- [ ] Hosted Sentry account (EU region) and DSNs for API, admin and mobile.
- [ ] Cloudflare account for Pages and Turnstile.
- [ ] GitHub: create the `staging` environment with `RAILWAY_TOKEN`, `STAGING_API_URL`, `STAGING_ADMIN_URL`
      (see docs/railway.md).
- [ ] Final Android application ID (placeholder `com.secondchapter.app`); it cannot change after the first
      Play Store upload. Depends on the product name.

## Raised by the iOS app, 2026-12-06

Owner decision 2026-12-06: iOS is in the MVP, through TestFlight, with Apple in-app purchase for Plus.
See `docs/ios.md`.

- [ ] **Apple Developer Program membership** (paid, yearly). As an organisation it needs a D-U-N-S number and the
      company's legal name; as an individual, the seller name shown in the App Store is the owner's own name.
      Blocks signing, TestFlight and App Store Connect.
- [ ] **Apple in-app purchase in India:** confirm with Apple's App Review Guidelines (3.1.1) and current
      India-specific rules whether any alternative to Apple's purchase is allowed for this app. Until confirmed,
      iOS uses Apple's purchase only, and Razorpay is never offered in the iOS app. TODO(owner, counsel).
- [ ] **App Store product IDs and prices** for Plus (monthly and any other plan), and how they relate to the
      Razorpay prices. Apple sets prices from its own price points, so they may not match exactly.
- [ ] **A sign-in for Apple's App Review.** Reviewers need to sign in without an Indian phone. Proposal: one
      review-only phone number, set by an environment variable, with a fixed code, accepted only in production,
      rate-limited, audited, and turned off after review. This is an exception to the OTP rules, so it needs the
      owner's approval.
- [ ] **Accounting for App Store sales (CA):** Apple is the seller for App Store purchases and pays us its
      proceeds. Payments are recorded with the member's price (0 in the sandbox) and kept like Razorpay records.
      Confirm with the CA how GST and the retention rule apply to them. TODO(CA).
- [x] **Terms version for iOS (iOS-3):** decided by the lead engineer on 2026-12-07, and easy to undo:
      `BILLING_TERMS_VERSION` is now 2, as `plan-terms.md` requires for any change of terms. Android members see the
      same wording; a plan screen left open since before the release reloads once (`terms_changed`). **Set
      `BILLING_TERMS_VERSION=2` on staging and production when this release is deployed.** To keep 1, revert that line
      and the version table in `plan-terms.md`.
- [ ] **Reply-guarantee extension for Apple subscribers:** Apple controls the renewal date; an extension uses
      Apple's renewal-date extension API (App Store Server API key needed). Handled manually in the pilot.
- [ ] **iOS screenshot blocking:** iOS has no public API to block a screenshot. Built: the photo screens are hidden
      in the app switcher and covered while the screen is recorded or mirrored. Not built: the "secure text field"
      workaround some apps use, which relies on undocumented behaviour and may break in an iOS update. Owner to
      accept, or ask for the workaround.

### Raised in iOS-4 (release), 2026-12-08

Steps for the owner, in order: `docs/ios-release.md`.

- [ ] **App Attest for production sign-in (iPhone).** Production refuses to send a sign-in code without a real app
      check, and only Play Integrity is planned, and not built yet (M2 item). The iPhone needs Apple's App Attest:
      the app proves it is the genuine app from the App Store, and the server checks Apple's attestation. Until
      both are built, an iPhone build can only use staging, so the TestFlight pilot with real members waits for it.
      Proposal: one auth slice that builds Play Integrity and App Attest together. Owner to schedule.
- [ ] **Terms of use for Apple subscriptions.** App Review requires the plan screen to link to the terms of use
      and the privacy policy. Built: the iPhone plan screen links Apple's standard licence agreement
      (`TERMS_URL` can point to our own page instead) and `<site>/privacy`. Owner and counsel: keep Apple's
      agreement, or publish our own terms page.
- [ ] **App Store listing choices** (`docs/store/app-store-listing.md`): name and subtitle, primary category
      (Lifestyle proposed; the App Store has no Dating category), the age-rating answers (the 18+ result
      proposed), support URL and copyright holder.
- [ ] **macOS build minutes.** The iOS release job runs on a GitHub macOS runner, billed at 10 times the Linux rate
      on a private repository. It runs only when started by hand. Owner to accept, or choose another way to build
      (for example on the owner's Mac).
- [ ] **Final app icon.** iOS now uses the Play placeholder ("PLACEHOLDER" on it). Fine for internal TestFlight;
      replace before external testers or review.

## Raised in the UI redesign (slice K), 2026-12-06

- [ ] **K-Q1, in-app offline banner.** Add `connectivity_plus` (BSD-3-Clause) to show "You're offline" across the
      app, or keep each screen's own "No internet connection" with Try again (today)? Owner decision; new
      dependency.

## Raised in the UI redesign (slice J), 2026-12-06

- [ ] **J-Q3, reports after the reported member deletes their account.** `reports.target_member_id` cascades on
      delete, so when deletion completes (within 24 hours), the reporter's report and its outcome disappear from My
      reports. "A member who has left" therefore shows only during those 24 hours. Options:
      (a) keep the report: make `target_member_id` nullable with `ON DELETE SET NULL`. This needs a migration; the
          admin queue must handle a missing member; and the reporter's note, which may describe the deleted person,
          stays until the existing retention purge;
      (b) keep today's behaviour.
      Owner decision; it touches what "delete means deleted" keeps.

## Raised in the UI redesign (slice E), 2026-12-06

- [ ] **`label()` generator.** `lib/widgets/labels.dart` says it is generated, but the script isn't in the repo,
      so slice E added the `ladderWhat_*` entries by hand. Either restore the script or drop the "generated" note.
      Engineering; no product impact.

## Raised in the UI redesign (slice B), 2026-12-05

- [ ] **Verification review time.** The in-review screen (B10) promises no time, because none is agreed. If you
      choose a target, such as "usually within 2 working days", it goes into `statusSubmittedBody`, the admin
      queue's ageing alert and the support runbook together. Owner decision.
- [ ] **Identity provider capture screen.** Until a provider and its SDK are chosen, a non-fake provider sends
      members to a person check (B-5). Follows "M3: provider for ID check and selfie liveness" below.

## Raised in M9 (pilot)

- [ ] Alert channel: which tool (Slack, Google Chat or Discord incoming webhook), and who is on it? A
      separate channel for production?
- [ ] Uptime monitor: Uptime Kuma on a second small machine, or a hosted free tier? It must run outside the
      production server.
- [ ] Play Console: the developer account, the final app name, `applicationId` (it can never change), the
      category (Dating or Lifestyle), and the support email.
- [ ] Upload key custody: who creates and holds the Play upload key, and where the offline copies live?
      Play App Signing on (recommended)?
- [ ] Play's web account-deletion requirement. Options:
      (a) a page on the promo site that explains in-app deletion, plus a support route (WhatsApp or email
          from the registered number) for people without the app;
      (b) a web sign-in by OTP with a delete button.
      Recommend (a) for the pilot. It needs a support contact.
- [ ] Play review access: reviewers need to sign in without an Indian SIM. A demo account with a fixed
      code that works only for one reviewer number in production? This is a security trade-off, so the
      owner decides.
- [ ] Razorpay as the payment method in a Play-distributed app: confirm with Play's payments policy for
      this category before turning on paid plans in production (counsel or owner).
- [ ] Play's current requirements for dating apps: check before the first submission.
- [ ] Final icon and store artwork (a designer?). Store screenshots come from demo accounts only.
- [ ] Telugu store text and in-app feedback strings: a native-speaker review. The Telugu short description
      is over Play's 80 characters.
- [ ] Data safety answers (`docs/store/data-safety.md`) for counsel. "Community" is now declared under race
      and ethnicity and religious beliefs (conservative, 2026-12-05).
- [ ] Sentry for Flutter (the M6 TODO): add it before the public launch? It changes the Data safety answer.
- [ ] Feedback prompt timing: 3 days after joining, then at most every 30 days. Confirm.
- [ ] Pilot testers: who are the ten, and five sample documents clearly marked SAMPLE.
- [ ] Health-report thresholds in the runbook (for example, more than 50 photos waiting means a second
      moderator): confirm staffing.
- [ ] Escalation contacts (admin on duty, engineer on call, owner). Keep them out of Git.

## Raised in M8 (hardening)

- [ ] Counsel: confirm the owner's proposals now built (retention, detached payment records, export scope;
      `docs/security/checklist.md`), and decide breach timelines and contacts, Sentry EU as data leaving
      India, consent wording, and the export response time.
- [ ] Backups: the proposal allows 14 to 30 days; 14 is configured. Keep 14?
- [ ] Point-in-time restore: accept a recovery point of up to 24 hours (nightly dumps) for the pilot, or add
      WAL-G archiving before launch?
- [ ] Pilot scale assumed for the load test: 2,000 members, with 200 active at once. Confirm.
- [x] Backup key custody (owner, 2026-12-10): the owner holds the `age` private key, one per environment, in
      their password manager plus a second offline copy. Staging's key was generated on the owner's laptop
      2026-12-10 (post-quantum `age1pq1…` recipient, needs age 1.3 or later to decrypt; the image has 1.4.0).
- [ ] Breach-response roles and contacts (`docs/security/breach-response.md`).

## Raised in M7 (payments), updated 2026-12-04

- [ ] **Google Play billing (blocks charging in the Play app).** Play's Payments policy requires Google Play
      Billing for in-app digital subscriptions. In India, an alternative system such as Razorpay may be offered
      **alongside** Play Billing as a user choice, not instead of it, with a lower Play fee when the member picks
      the alternative. Razorpay alone would likely be refused at review. Options:
      (a) Play Billing plus Razorpay as user choice (recommended: the Razorpay work is kept, and Play's alternative
          billing APIs and UX rules apply);
      (b) Play Billing only.
      The pilot is not blocked, because Plus is free and checkout is closed. Decide before paid plans start;
      either way it is about a milestone of work.
- [x] **Build the pilot-ending reminder** (owner I-Q2): built 2026-12-06 (`pilot-ending` job, plan-screen
      countdown). See `docs/billing/plan-terms.md`.
- [ ] Set `FEATURE_FREE_PLUS_UNTIL` to 8 weeks after the first real members join, once the launch date is known.
      Owner action.
- [ ] Counsel: the refund table and the 48-hour window for unwanted renewals (`docs/billing/plan-terms.md`),
      under the e-commerce consumer rules and RBI e-mandate rules.
- [ ] GST tax invoices: are Razorpay's enough, or must the app issue them (GSTIN, SAC, tax split)? Ask the CA.
- [ ] Price changes for existing monthly members: keep their old price (simplest with Razorpay plans), or
      re-authorise?
- [ ] Razorpay: switch on the pre-debit notice for subscriptions, and register the live webhook. The account,
      KYC and keys are done (owner, 2026-12-04).
- [ ] CA: how many years must payment records be kept? Records of deleted accounts are kept detached; the
      placeholder is 8 years (`RETENTION_ACCOUNTING_RECORDS_YEARS`).

## Raised in M4–M6

- [ ] Automatic photo and text moderation provider (vision/LLM): data-processing terms first. Today every
      photo is reviewed by a person and text is checked by rules.
- [ ] Push notifications (FCM): confirm. In-app and real-time notifications work without push.
- [ ] Support: who is the named escalation owner (`SUPPORT_ESCALATION_OWNER_STAFF_ID`), and should
      escalation also send email or WhatsApp (no outbound email provider exists)?
- [ ] Matching pairs a woman with a man, from the current gender options (see M2). Confirm.
- [ ] Reply rate: answered share of likes and number requests received 7–90 days ago; fewer than 3 shows
      "New member". Should a low reply rate hide a profile (spec mentions a threshold)?
- [ ] City list: 14 Telangana and Andhra Pradesh cities and towns (`Cities.All`). Add or remove before the
      pilot?
- [ ] Report outcomes: is "suspended" (cannot sign in, hidden) the right strongest action, or also delete?

## Raised in M2

- [ ] SMS fallback provider with DLT registration (sender id and templates). Needed for real SMS and for
      SMS Retriever autofill.
- [ ] Meta: WhatsApp business verification and an approved AUTHENTICATION template in English and Telugu;
      Graph API version to pin.
- [ ] Google Play Integrity: a Google Cloud project and service account. Production refuses to send codes
      until this is done.
- [ ] Gender options beyond "woman" and "man"? Matchmaking rules depend on this (FR-02 says only "set by
      the user").
- [ ] Truecaller one-tap: wanted for the pilot, or later?
- [ ] Refresh-token lifetime (30 days) and access-token lifetime (15 minutes): fine for the pilot?

## Raised in M1

- [ ] Contact address for the site footer and for deletion requests (`PUBLIC_CONTACT_EMAIL`).
- [ ] Counsel: privacy policy text (the `/privacy` page is a factual draft) and the retention period for
      waitlist entries.
- [ ] Cloudflare: Turnstile site and secret keys, a Pages project, and a Web Analytics token, for staging
      and production.
- [ ] Waitlist deletion requests are handled by hand until an admin tool exists (planned with M2/M8
      deletion work).

## Raised in M0

- [ ] Telugu copy on the site and in the app was written by the engineer; needs native-speaker review
      before anything public (TODO(content)).
- [ ] Counsel: internal privacy notice for reviewers and staff that mentions IP logging on sign-in and
      admin actions.
- [ ] Tailscale: confirm the current free-plan terms cover our number of staging users (only if admin option B
      is chosen on Railway).
- [ ] Production admin access: moved to "Raised by the move to Railway" above.
- [ ] Database roles: separate migration owner from the runtime app user (least privilege) — planned M8
      unless wanted earlier.

## Later milestones

- [ ] M3: provider for ID check and selfie liveness (FR-10). None is named in the stack; the interface
      and a fake exist (`IIdentityCheckProvider`).
- [ ] M3: OCR provider (`IDocumentOcr`). Self-hosted Tesseract would keep documents in India; Azure
      Document Intelligence and similar services may not.
- [ ] M3: please confirm the added `info_requested` state (the spec has the action but no state).
- [ ] M3/M6/M8: key management for document and message-body encryption beyond environment secrets
      (KMS or Vault).
- [ ] M3: documents bucket is now a Railway bucket in Singapore (2026-12-09); its lifecycle-rule support is a
      [Verify] item above.
- [ ] M6: confirm docs/milestones/M6.md (written from the spec backlog because the file was empty).
- [ ] M6: push notifications (FCM) and analytics (PostHog?) are in the brief only;
      confirm and add to the stack.
- [ ] M7: one paid plan (release plan) vs one paid plan plus a one-week plan (FR-80).
- [ ] Missing from /docs: the validation doc the brief refers to.
- [ ] From the spec: reviewer training and audit; free Plus for women in the pilot;
      reply-guarantee wording; reply-rate threshold for hiding profiles.
- [ ] Brief still lists Azure services in its main table and cost drivers; the spec
      and CLAUDE.md supersede them.

## Resolved

- 2026-12-09 — Hosting: Railway, one project with environments staging and production, region Singapore. Replaces
  Coolify on an India-region VPS; the CLAUDE.md data-location rule changed the same day. Owner decision; follow-ups
  are under "Raised by the move to Railway".

- 2026-12-06 — Pilot length: 8 weeks from the first real members joining, set by `FEATURE_FREE_PLUS_UNTIL` once the
  launch date is known; a reminder 7 days before the end. Owner decision I-Q2.
- 2026-12-06 — Reply guarantee during free Plus: not offered; it comes with paid plans. Owner decision I-Q1; the plan
  screen leaves it out of the unlocks while free Plus is on.

- 2026-12-06 — Picker copies left in the app cache (raised in slice H). Fixed: the app deletes the pickers' copies
  as soon as it has read the file, and again on start, sign-out and account deletion. Owner approved the fix.

- 2026-12-06 — E-Q1: Chats are ordered by most recent activity (newest message, or when the match was made).
  Owner decision; `GET /v1/matches` changed its order, fields unchanged.

- 2026-12-05 — Staff management is built: admins add staff with a one-time password (replaced by the person after
  the authenticator step), change roles, remove or give back access, and reset authenticators and passwords. A lost
  authenticator is handled by an admin reset; there are no recovery codes.

- 2026-12-05 — Verification documents are deleted at decision time, approved or rejected; only the outcome and
  the audit record stay. An appeal needs a fresh upload. (`DOCUMENTS_REJECTED_RETENTION_DAYS` is removed.)
- 2026-12-05 — Staff IPs kept 365 days; support tickets 12 months (owner proposal for counsel).
- 2026-12-05 — Payment records are kept after account deletion for accounting, detached from the member, and the
  privacy page says so. The period is for the CA.
- 2026-12-05 — The export holds the member's own profile, Chapter Card, matches, own messages, requests and
  payments; never other members' data or internal moderation notes.
- 2026-12-05 — Sentry EU is treated as data leaving India in the privacy page and Data safety form.
- 2026-12-05 — Data safety is declared conservatively; "community" goes under race and ethnicity and religious
  beliefs.

- 2026-12-04 — Prices include GST: Plus monthly ₹399 (renews automatically, stop any time), Plus week ₹99
  (one-off). All renewal, cancellation and refund clauses are shown before payment, from versioned terms
  (`docs/billing/plan-terms.md`, version 1).
- 2026-12-04 — Plus unlocks stay as built (25 daily suggestions, reply guarantee). AI analysis and suggestions
  for better matches come later as a new unlock.
- 2026-12-04 — No gender-based pricing. During the pilot Plus is free for everyone.
- 2026-12-04 — Reply guarantee (lead engineer's proposal, owner delegated): 3 different verified, active people
  contacted in the first 14 days with no reply. The remedy is one more period free, or a full refund if
  preferred. Once per paid period, handled by hand in the pilot.
- 2026-12-04 — Refunds: full for errors and duplicates, or an unwanted renewal raised within 48 hours, or the
  reply guarantee. No partial refunds otherwise. Deleting an account stops renewal at once, with no refund of
  unused days.
- 2026-12-04 — Razorpay: the company is registered, KYC is done and the keys are ready. Alternatives are kept in
  mind if Play requires them (see the open question on Play billing).

- 2026-12-02 — Rung 3 (last name and phone) and the FR-51 "number request" are the same thing: a number
  request asks to open rung 3 and shows in the request tracker.
- 2026-12-02 — Discovery shows a text card (first name, age, city, verified badge, status, children,
  one line, last active, reply rate), no photo. A mutual like opens rung 1 (blurred photo) automatically.
- 2026-12-02 — Requests are the source of truth for likes, message requests and number requests; a Match
  is created when a like is accepted and drives chat and the Reveal Ladder.
- 2026-12-02 — M6 scope taken from the spec backlog (chat, notifications, safety and reporting, support).

- 2026-12-02 — Staff audit records store the client IP, only for staff sign-ins and admin actions (never
  members), in a separate maskable table; masked after a retention period (counsel to confirm); never in
  analytics or error reports.
- 2026-12-02 — Staging admin is reachable only over Tailscale. Production admin: login + authenticator +
  Tailscale or IP allowlist, decided before M3.

- 2026-12-01 — Admin login: ASP.NET Core Identity, email + password + mandatory TOTP,
  no self-registration, seeded first admin, lockout, short sessions, roles reviewer /
  support / admin, every login and action audited.
- 2026-12-01 — Admin deployment: separate Blazor Server container on the internal
  Docker network, own subdomain; API admin endpoints not exposed through the public
  proxy. Optional IP allowlist or Tailscale; Cloudflare Access later as an extra layer.
- 2026-12-01 — Environments: staging in M0; small production server in M1 with
  backups from day one; full hardening in M8. One provider for both.
- 2026-12-01 — Promo site on Cloudflare Pages with Turnstile captcha.
- 2026-12-01 — Errors: hosted Sentry (EU), PII off, in-app scrubbing of phones, tokens
  and request bodies; never document content or chat text. GlitchTip as fallback.
- 2026-12-01 — .NET 10 (current LTS); container registry GHCR.
- 2026-12-01 — global.json pins .NET SDK 10.0.400 (feature band 4xx, rollForward latestFeature); local
  machine uses 10.0.404 installed to ~/.dotnet.
- 2026-12-01 — Valkey 8 (BSD) as the Redis-compatible cache; Redis 7.4+ licences (RSAL/SSPL, AGPL) avoided.
