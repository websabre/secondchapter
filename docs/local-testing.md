# Run it locally and try it by hand

Everything runs on your laptop: the API, the admin console, Postgres, Valkey and fake S3 run in Docker. The Android
app runs in the emulator. Nothing is sent to WhatsApp, SMS, Razorpay or Sentry.

## 1. Start the stack (once per session)

```bash
cp -n infra/env/local.env.example infra/.env          # first time only
docker compose -f infra/docker-compose.yml --env-file infra/.env up -d --build
```

This also creates the demo members (`seed-demo`). To check it is up:
- API: http://localhost:8080/v1/status should return 200;
- Admin console: http://localhost:8090.

Stop it with `docker compose -f infra/docker-compose.yml down`. Add `-v` to wipe the database; the demo members are
then created again on the next `up`.

## 2. Start the app

```bash
flutter emulators --launch Second_Chapter   # or any emulator with 2 GB or more free
cd apps/mobile
flutter run --dart-define=API_BASE_URL=http://10.0.2.2:8080 --dart-define=APP_ENV=local
```

If the install fails with `INSTALL_FAILED_INSUFFICIENT_STORAGE`, the emulator is full: the debug app needs about
350 MB free to install. Use an emulator with more storage, or remove apps you no longer need from it.

`10.0.2.2` is how the Android emulator reaches your laptop. On a real phone on the same Wi-Fi, use your laptop's IP
instead, for example `http://192.168.1.20:8080`.

## 3. Sign in as a demo member

Enter the number, then the code **123456**. No message is sent.

| Number | Who | What you can try |
| --- | --- | --- |
| 9000000001 | **Lakshmi**, 46, widowed, Telugu | Matched with Ravi, with a short chat. Climb the Reveal Ladder, chat, report or block. Suresh is in her suggestions. |
| 9000000002 | **Ravi**, 49, divorced, English | Matched with Lakshmi. A like from Anitha is waiting: accept it to make a match. |
| 9000000003 | **Anitha**, 41, divorced, Telugu | Her like to Ravi shows as sent or seen. Suresh is in her suggestions. |
| 9000000004 | **Suresh**, 44, widowed, English | No connections yet. Lakshmi and Anitha are in his suggestions: like one, then sign in as her and like back. |
| 9000000005 | Nobody yet | The full sign-up: age gate, consent, name, Chapter Card and verification. |

All four live in Hyderabad, are verified and are active. They have no photos, so the app shows placeholders; upload
some from the profile screen.

To switch person, use Me, then Sign out, and sign in with another number. To be two people at once, run a second
emulator.

**Limits still apply to demo numbers**, as they do for everyone: a 30-second wait before resending, 3 codes per
number in 10 minutes, and a 15-minute lock after 5 wrong codes. If a number is locked, wait, or restart Valkey with
`docker compose -f infra/docker-compose.yml restart valkey`.

Any other number also works: its code is random. Read it in the admin console under Test codes, or at
`http://localhost:8080/dev/otp?phone=9876543210`.

## 4. Sign in to the admin console

http://localhost:8090, with the account from `infra/.env`:
- email `admin@localhost.test`;
- password `Local-Dev-Only-1!`.

The first sign-in asks you to set up an authenticator app (Google Authenticator, Microsoft Authenticator, 1Password
and similar): scan the QR code and enter the 6-digit code. This is the security rule for staff, so there is no
bypass, even locally. After a `down -v` you set it up again.

From the console you can:
- approve verification for 9000000005 after it submits (Verification queue);
- handle Reports, Support tickets and photo Moderation;
- see Billing, Operations, Feedback and the Waitlist;
- read the last code sent to any non-demo number (Test codes);
- add, change and remove staff accounts (Staff).

To try the reviewer or support views, add a person under **Staff**. Copy the one-time password it shows, then
sign in as them in a private browser window. They set up their own authenticator and choose a password.

## 5. Things to try

1. **Sign-up and verification.** Use 9000000005 in the app and upload any PDF as the document; it is a fake check.
   Then, in the admin console, claim the case and approve it. Back in the app, the badge appears.
2. **Rejection and appeal.** Reject a case with a reason. The app shows the reason and asks for a fresh upload before
   the Appeal button turns on.
3. **Match.** As Suresh, like Lakshmi. As Lakshmi, open Requests and accept. The chat opens for both, free.
4. **Plans.** Open Plans to see the prices, the terms and the live count. The payment gateway is fake locally:
   payments succeed without money.
5. **Privacy.** Me, then Privacy and your data, then Get a copy of my data. Or delete the account: locally the deletion job runs
   within seconds.

## Safety of the demo accounts

- The fixed code works only when the API runs as **Development**. It is set in `appsettings.Development.json`
  (`Otp:DemoCode`, `Otp:DemoPhones`). Staging and production refuse to start if it is set (tested in
  `DemoAccountsTests`).
- `seed-demo` refuses to run outside Development.
- The demo code still goes through the normal path: it is stored only as a hash, used once, and expires in
  5 minutes.
