# M2 — Auth: status report

Spec: [M2.md](M2.md) (FR-01, FR-02, FR-03, FR-70 skeleton). Checkpoint: sign in under 60 seconds on a test
device; a failed code offers resend and fallback; under-18 sign-up is blocked; abuse tests for rate limits pass.

## Checkpoint evidence (2026-12-02)

| Check | Evidence |
| --- | --- |
| Sign in under 60 s on a test device | Android emulator (API 36.1), profile build against the local API. `integration_test/sign_in_e2e_test.dart`: code accepted **3.3 s** after launch, full onboarding done at **4.1 s**. The test types instantly, so a person's typing comes on top. A timed manual run on a real phone is still to do (demo step 5). |
| A failed code offers resend and fallback | Widget tests `a wrong code shows tries left and offers resend and SMS at once` and `if WhatsApp fails the member can switch to SMS`; API test `Whatsapp_failure_offers_sms_and_sms_works`. |
| Under-18 sign-up is blocked | API test `Under_18_sign_up_is_blocked_and_only_the_block_is_recorded`: the account, consents and tokens are gone, and the audit record carries no id, phone or date. Widget test `under 18 is blocked and nothing stays signed in`. |
| Abuse tests for rate limits | API tests for: per phone, per device across many phones, per IP, the global daily cap (pumping), +91-only numbers, attestation required, the endpoint limit on code guessing, 5 wrong codes lock the phone, single-use codes bound to a device, expiry. |
| OTP stored only as a hash, 5-minute expiry, 5 attempts | `OtpService`: an HMAC with a secret pepper in Valkey, TTL 300 s, and a lock after 5 attempts. Raw phone numbers are never Redis keys. A test asserts that neither the code nor the phone appears in any log line. |

## What was built

- **API:**
  - members, profile identity and consent records;
  - `POST /v1/auth/otp/request`, `/verify`, `/refresh` and `/logout`;
  - `GET /v1/me`, `PUT /v1/me/language`, `POST /v1/me/consents`, `PUT /v1/me/identity` and `DELETE /v1/me`;
  - `GET /v1/consents/account`.
- **OTP senders:** a fake (in development and tests; Production refuses to start with it) and the WhatsApp
  Cloud API authentication template. The SMS provider is not chosen yet.
- **Tokens:**
  - JWT access tokens for 15 minutes;
  - refresh tokens for 30 days, stored hashed and rotated;
  - reusing a token, or using it from another device, revokes the whole family.
- **Identity:**
  - name, gender and date of birth are set only by the member;
  - edits are audited by field name only;
  - an `IIdentityChangeListener` hook sends verified members back to review (M3).
- **Deletion:** signs the member out everywhere at once. A Hangfire job removes all member data and their
  waitlist row, and an hourly sweep acts as a backstop.
- **Admin:** a "Test codes" page (admin only, audited) shows the fake sender's code on staging.
- **App:** language choice, phone, code, consent, name, gender, date of birth, home. Plus biometric or
  screen-lock unlock, sign-out and delete.

## Tests

API: 97 unit and 62 API tests. Admin: 20. Mobile: 14 widget tests and 1 end-to-end run on the emulator.

## Demo script

1. `docker compose -f infra/docker-compose.yml --env-file infra/.env up -d --build`. Development uses the
   fake sender, and attestation is off.
2. Start an Android emulator, then `cd apps/mobile && flutter run --dart-define=API_BASE_URL=http://10.0.2.2:8080`.
3. Choose **తెలుగు** and enter a test number. Read the code with
   `curl "localhost:8080/dev/otp?phone=<number>"`. On staging, use the admin console's **Test codes** page.
4. Type one wrong code. You see the tries left, **Send a new code** and **Send by SMS instead**. Then type
   the right code.
5. Accept the consent. Enter a name, gender and date of birth. Switch language halfway through: the name
   you typed stays. **Time this on a real phone: it should take well under 60 seconds.**
6. Under Settings, turn on fingerprint or screen-lock unlock. Close and reopen the app: it asks to unlock.
7. Sign out, then sign up again with a new number and a date of birth 15 years ago. You see the
   under-18 screen. In `psql`, `select action, actor, target from audit_log order by id desc limit 3` shows
   `member.signup.blocked_underage` with no target.
8. Delete the account from Home. The app shows the 24-hour message. The `members` row disappears once the
   job runs (immediately, locally).

## Not done (and why)

- **Real SMS fallback.** No DLT-registered provider has been chosen (open question). SMS works only with
  the fake sender.
- **WhatsApp live sending.** Needs Meta business verification and approved templates in English and
  Telugu.
- **Play Integrity attestation.** Needs a Google Cloud project linked to the Play listing. Production fails
  closed until it is implemented. Staging uses the fake mode.
- **Truecaller one-tap** (optional in the spec) and **passkeys.** Not started.
- **Android SMS Retriever autofill.** It needs the app hash inside the SMS template, which depends on the
  SMS provider. For now the code field offers the one-time-code autofill hint.
- **Deletion confirmation message by SMS or WhatsApp.** Comes with notifications in M6. The app shows the
  confirmation now.
- **Sentry in the Flutter app.** In M6, with the DSNs.
