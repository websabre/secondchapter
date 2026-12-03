# M9 — Pilot: status report

Spec: [M9.md](M9.md). Covers release, monitoring and the feedback loop. Checkpoint: a dry run with 10 internal
users passes the full journey from sign-up to payment and deletion; the alert test fires; the runbook is
complete.

## Checkpoint evidence

| Check | Evidence |
| --- | --- |
| A 10-user dry run, sign-up to payment and deletion | `PilotDryRunTests.Ten_members_complete_sign_up_to_payment_and_deletion` (runs on every CI run). Ten members (five women, five men):<br>1. sign up by OTP and complete identity and the Chapter Card;<br>2. submit verification, and a reviewer approves them;<br>3. like and match in pairs, then chat both ways;<br>4. see the plan screen (with the live count), pay for Plus week (signature-checked), and send feedback;<br>5. delete their accounts.<br>Then the test checks:<br>• the funnel counted each step **exactly 10 times**;<br>• the health report shows ≥10 Plus members and contains no names;<br>• no member, match or payment row remains, nor any feedback linked to them;<br>• the aggregate funnel is unchanged after deletion. <br>The manual run with real phones is the checklist in `docs/ops/pilot-dry-run.md`. It waits for the staging server, Play internal testing and Razorpay test keys (owner actions). |
| The alert test fires | Automated: `Alerts_fire_on_otp_and_payment_failures_and_only_once_an_hour`. OTP and payment failures raise alerts; a second run within the hour does not repeat them. The admin **Send test alert** is tested in the admin suite, including a refused channel (it shows "Check Alerts__WebhookUrl"). On staging or production, Operations, then Send test alert, posts to the real channel (pilot checklist). |
| The runbook is complete | `docs/ops/runbook.md` covers:<br>• ground rules and a daily rhythm, with health-report thresholds;<br>• reviewers: claim, checks, approve, more information, reject with each reason code, appeals and forgery;<br>• support: moderation, reports with each outcome, tickets with common answers, payments, refunds, the reply guarantee and feedback;<br>• admins: staff accounts, the alert response table, escalation.<br>Every UI label it quotes was checked against the app and console strings. The contact names are a TODO for the owner, and are kept out of Git on purpose. |

## Built

- **Analytics funnel, with nothing sensitive in it.**
  - `funnel_daily (day, event, count)` is the only store. It has no member id, phone, device or IP, so
    there is nothing to delete with an account.
  - Steps: `waitlist_joined`, `signed_up`, `verification_submitted` (first submission only), `verified`,
    `first_match`, `first_message`, `first_payment`. Each counts a person once.
  - No third-party analytics SDK in the app.
  - The admin sees the funnel for 1, 7, 30 or 90 days, with step-to-step conversion.
- **Alerts** (`AlertsJob`, every 5 minutes) cover:
  - OTP failure count and rate;
  - payment failures;
  - rejected webhooks;
  - the Hangfire backlog and failed jobs;
  - disk over 80%;
  - verification waiting over 48 hours;
  - overdue reports.

  Counters are 5-minute Valkey buckets with counts only. Each alert is de-duplicated for an hour, and all go
  to one incoming webhook (Slack, Google Chat or Discord). Thresholds are under `Alerts:*`. With no channel,
  alerts are logged as errors (so they reach Sentry), and the test button fails.
- **Daily health report** at 08:00 IST. It stores counts as jsonb in `health_reports` and posts a summary to
  the channel. Admins can run it again; it is audited. Support and admins can read past reports in the
  console.
- **In-app feedback:**
  - the server decides when to ask: 3 days after joining, then at most once a month, with a context
    (`after_first_match`, `after_payment`, `general`);
  - the app asks once, with "Not now" remembered;
  - one screen with five labelled answers, an optional note (up to 1,000 characters) and "you may contact
    me";
  - **anonymous unless they opt in.** The member id is stored only then, and the row is deleted with the
    account;
  - also reachable at any time from Me, then "Send feedback";
  - Telugu and English, and it passes the 200%-text and guideline checks;
  - admins and support read it on the Feedback page.
- **Admin console:**
  - Operations: funnel, health reports, run report and send test alert (both admin only);
  - Feedback.
  - Reviewers can open neither page.
- **Android release:**
  - signing from `android/key.properties` or CI secrets;
  - `-PrequireReleaseSigning=true` fails a store build that has no key;
  - R8 minify and shrinking, with Razorpay keep rules;
  - obfuscated Dart, with symbols kept privately.
  - **Tested locally:** a bundle built with a throwaway upload key was signed by that key (`jarsigner`
    verified), and the build without a key failed as intended.
- **Release workflow** (`.github/workflows/release.yml`, manual only):
  - `production` moves the `production` image tag to a staging-verified `sha-…`, triggers Coolify, and
    smoke-tests that exact version. Rollback is the same run with the previous sha. The `production`
    GitHub environment can require a second approver;
  - `android` builds the signed `.aab` and keeps it, with the mapping and symbols, as an artifact.
- **Store listing:**
  - `docs/store/listing.md`: English and Telugu texts, and the steps before the first upload;
  - `docs/store/data-safety.md`: the Data safety form draft, taken from the code;
  - placeholder icon and feature graphic, clearly marked.
- **Production config:** `ALERT_WEBHOOK_URL` and `ALERT_ENVIRONMENT` in compose and the env examples;
  `IMAGE_TAG=production`; Uptime Kuma (external) guidance in `docs/deploy.md`.

## Tests

| Suite | Count | Result |
| --- | --- | --- |
| API unit | 173 (+5: feedback rules, funnel order) | pass |
| API integration (Testcontainers) | 122 (+3: the pilot dry run, alerts, feedback prompt timing) | pass |
| Admin | 38 (+5: Operations and Feedback pages, roles, a refused alert) | pass |
| Mobile | 93 (+7: the feedback prompt, screen, Telugu, and the accessibility checks for the new screen) | pass |
| Web | 13 | unchanged |

Migration `Pilot` applies on a clean database (the test fixture) and on the previous release: the local M8
database with 2,000 load-test members was migrated in place, and every row was kept.

## Demo script

1. `dotnet test apps/api/SecondChapter.slnx --filter FullyQualifiedName~Pilot`: the 10-member journey,
   alerts and prompt timing pass.
2. `docker compose -f infra/docker-compose.yml up -d --build`, then sign in to the admin at
   `http://localhost:8090`. **Operations** shows the funnel. Click **Run today's report now** and the
   report appears below.
3. **Send test alert**: in Development without a webhook it is recorded (see the API log, "Alert test-…").
   Set `ALERT_WEBHOOK_URL` to a test Slack, Google Chat or Discord webhook, restart the API, and click again:
   the message arrives in the channel.
4. In the app, under **Me**, tap **Send feedback**. Choose "Good", type a note and send. It appears on the
   admin **Feedback** page as Anonymous. Send another with "you may contact me" on: it shows the member id.
5. Read `docs/ops/runbook.md` as a new support person would. Check every console label it names.
6. `cd apps/mobile && flutter build appbundle --release -PrequireReleaseSigning=true`, with no key: it
   fails, with the message about the upload key.
7. Read `docs/store/listing.md` and `docs/store/data-safety.md`, and mark what you would change.
8. When the staging server exists, follow `docs/ops/pilot-dry-run.md` with the ten testers.

## Not done

- **The manual 10-person run on real phones, the alert reaching a real channel, and the production deploy.**
  The code, workflow and checklists are ready. They need the owner actions first: server, domain, Play
  Console, Razorpay keys and the alert channel.
- **Play Integrity attestation.** Production sign-in fails closed until it is implemented. It needs the
  Play Console app id and a Google Cloud project.
- **Sentry for Flutter** (the TODO from M6). The Data safety draft says "no crash logs" until it ships.
- **Final launcher icon and store artwork.** Placeholders only.
- **A web account-deletion route**, which Play requires (open question).
- **Uploading to Play from CI** (needs a Play service account). It is a manual upload for now.
- **The load test on the real VPS** (from M8).
- **Local bundle strip warning:** on this laptop, Flutter could not strip native debug symbols because the
  Android `cmdline-tools` are missing. The bundle is signed and complete. CI runners have the tools.
