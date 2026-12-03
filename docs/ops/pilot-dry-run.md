# Pilot dry run: 10 internal users (M9 checkpoint)

Goal: ten people from the team go from sign-up to payment and then to deletion, on the real build, before
any member of the public does. It runs in two parts:
1. **Automated**: `PilotDryRunTests.Ten_members_complete_sign_up_to_payment_and_deletion` runs the same
   journey through the API on every CI run.
2. **Manual**: the checklist below, on staging (test-mode Razorpay, the fake ID check) with the internal
   testing build from Play.

## Before

- [ ] Staging is on the release candidate. The smoke test passed and `release-check.sh` passed.
- [ ] Internal testing track on Play has the signed bundle. The ten testers are added by email.
- [ ] Five testers sign up as women and five as men, all in Hyderabad or Visakhapatnam. Use real phones;
      staging shows codes on the admin Test codes page.
- [ ] Each tester has a **sample** decree or death certificate. Never use a real person's document.
      TODO(owner): prepare five clearly marked SAMPLE documents.
- [ ] `FEATURE_PAID_PLANS=true` on staging, with Razorpay test keys. Testers pay with Razorpay's test
      card or UPI.
- [ ] A reviewer and a support person are signed in to the staging console.
- [ ] `ALERT_WEBHOOK_URL` on staging points to the team channel.

## Each tester (tick in the team sheet; no personal data in the sheet)

1. [ ] Install from the internal testing link. Choose Telugu or English.
2. [ ] Sign in with the phone code. Accept consent, enter name, gender and date of birth.
3. [ ] Fill the Chapter Card and the details. Upload 2 photos.
4. [ ] Verification: consent, claim, ID and selfie check, upload the sample document, submit.
5. [ ] The reviewer approves (or asks for more information once, then approves). The badge appears.
6. [ ] Today shows suggestions. Like two people; accept a like you received.
7. [ ] With a match: send and receive a message. Open rung 1, then rung 2, of the Reveal Ladder.
8. [ ] Plans: check the price, the unlocks and the live count before paying. Pay for Plus week (test). Then
       stop renewal on a monthly plan, if you are testing the monthly plan.
9. [ ] Send feedback (Me, then Send feedback). Half the testers tick "you may contact me".
10. [ ] One tester reports another (pre-arranged). Support resolves it within the hour, and the reporter
        sees the outcome.
11. [ ] Privacy: pause, then resume. Download a copy of your data.
12. [ ] Delete the account. Check you are signed out. Signing in again with the same number starts a new,
        empty account, with none of the old profile.

## The team checks

- [ ] Operations, then Funnel (Days = 1): each step shows 10 (waitlist counts only testers who used the
      site).
- [ ] Operations, then **Run today's report now**: the report arrives in the channel, with no names or
      numbers in it.
- [ ] Operations, then **Send test alert**: it arrives in the channel. **(Alert test of the checkpoint.)**
- [ ] Feedback page: 10 responses, with only the opted-in ones showing a member id.
- [ ] Within 24 hours of step 12: the health report shows `deletions_pending` = 0. The engineer runs the
      deletion scan (`DeletionEndToEndTests` is the automated version) on staging for one tester's id.
- [ ] Note every confusing screen or wording. File each as an issue with a screenshot made from a **test
      account only**.

## Pass criteria

All ten complete steps 1–12 without help from an engineer. No alert fires except the test. The funnel and
the report match what happened. Every deletion is complete within 24 hours.

## Record of runs

| Date | Build | Result | Notes |
| --- | --- | --- | --- |
| 2026-12-03 | API commit with `PilotDryRunTests` | Automated PASS (10 members, sign-up to deletion) | Manual run waits for the owner actions: staging server, Play internal track, Razorpay test keys |
