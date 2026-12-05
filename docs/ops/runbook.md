# Operations runbook: reviewers and support

This runbook is for the people who run Second Chapter day to day: reviewers, support and admins. It covers
what to do, in what order, and when to hand over to someone else. Engineering procedures are elsewhere:
- deploy: `docs/deploy.md`
- backups: `docs/ops/backup-restore.md`
- breaches: `docs/security/breach-response.md`

## Ground rules (every role)

1. **Everything you do is recorded.** Every sign-in, every document you open and every decision goes into an
   audit log that cannot be edited. Only do what the case in front of you needs.
2. **Never move member data out of the console.** That means no screenshots, no photos of the screen, no
   copying phone numbers or documents into WhatsApp, email or notes. If something must be escalated, send
   the case link or the ticket number (SC-…), never the content.
3. **Speak to members only through the app.** Use support ticket replies and report outcomes. Never call or
   message a member from a personal phone.
4. **Always give a reason.** Every rejection needs a reason the member can read and an appeal path. The
   console makes you choose one.
5. **Stop and escalate when unsure.** This applies to anything that looks like fraud, a threat to someone's
   safety, a minor, or a legal demand (police, a court, a lawyer). See [Escalation](#escalation).

## Daily rhythm

| When (IST) | Who | What |
| --- | --- | --- |
| 08:00 | Admin on duty | Read the **daily health report** in the alert channel. Act on any number marked overdue (below). |
| Morning and afternoon | Reviewers | Clear the **verification queue**, oldest first. Nothing should wait more than 48 hours (an alert fires at 48 hours). |
| Twice a day | Support | Go through **Reports** (24-hour deadline), **Support** tickets (promised response time, 24 hours by default) and **Moderation** (photos and profile lines). |
| Weekly | Admin | Check **Billing**, then Reply guarantee. Check the **Feedback** page and the **Operations** funnel. |
| Monthly | Admin and engineer | Run the restore drill (`infra/scripts/restore-drill.sh`) and record the result. |

### Reading the health report

These are counts only; no names. Act when:
- `verification_oldest_waiting_hours` is over 24: reviewers prioritise the queue today.
- `reports_overdue` is above 0: support handles these first. Each one breaks the 24-hour promise.
- `tickets_overdue` is above 0: support replies now. These also escalate to the named owner automatically.
- `photos_waiting_review` is above 50: add a second moderator for the day.
- `payments_failed_24h` is high compared with `payments_paid_24h`: tell the engineer on duty, since
  Razorpay may be having trouble.
- `deletions_pending` stays above 0 for more than a day: tell the engineer, because deletion must finish
  within 24 hours.

## Reviewers: verification (Clear-to-Match)

Console: **Verification queue**, then a case. Only reviewers and admins can open it.

1. **Claim** the oldest case. Only the person who claims a case can open its documents. Don't claim more
   than you are working on now.
2. Check, in this order:
   - **Identity check result** (ID photo and selfie). If it says "needs a person", compare the selfie with
     the ID yourself.
   - **Document type:** a divorce decree for divorced or separated, or a death certificate for widowed.
     It must match what the member claimed.
   - **Name:** the name on the document matches the member's name (allow for initials, spelling and
     transliteration; a surname change after marriage is normal).
   - **Status:** the document actually shows the divorce, the legal separation or the death.
   - **Signs of tampering:** different fonts, edited dates, missing seals, a screenshot of a screenshot.
3. Decide:

   | Decision | When | Reason to choose |
   | --- | --- | --- |
   | **Approve** | Everything above checks out | n/a. The documents are deleted at once, and the member gets the badge. |
   | **Ask for more information** | It is fixable: a blurred page, a missing page, the wrong document | Write one plain sentence of what to send. No jargon. |
   | **Reject** | It cannot be fixed by sending a better copy. The documents are deleted at once. | `document_unreadable`, `document_not_accepted`, `name_mismatch`, `status_not_shown`, `identity_not_confirmed`, or `suspected_forgery` |

4. **Appeals** come back into the queue marked as an appeal, with a fresh copy of the document: the member must
   upload again, because the first copy was deleted when you decided. If you can, give the appeal to a
   different reviewer from the one who rejected it.
5. **Suspected forgery:** reject with `suspected_forgery`, then tell an admin, who decides whether to
   suspend. Don't contact the member yourself.
6. **Never** download, print, photograph or forward a document. The console does not cache them. Documents are
   deleted as soon as you decide, whether you approve or reject. Only the outcome and the audit record stay.

## Support

### Moderation (photos and profile lines)

Console: **Moderation**.

- **Photos.** Approve a clear, recent photo of the member alone. Reject with a reason:
  - `no_clear_face`;
  - `not_you` (it doesn't match the verified selfie);
  - `group_photo`;
  - `low_quality`;
  - `contact_details`: a phone number, handle or QR code in the image;
  - `inappropriate`.
- **Profile line.** Reject with `contact_details` (phone numbers, handles, UPI ids) or `inappropriate`.
  Rules already block the obvious cases; you see what they could not decide.
- The member always sees the reason and can appeal. Appeals come back to this page.

### Reports

Console: **Reports**. Each one has a **24-hour deadline**, and the reporter sees the outcome.

1. Read the report and the context the console shows. Chat text appears only where the reporter included
   it.
2. Choose an outcome:

   | Outcome | When |
   | --- | --- |
   | `no_action` | Nothing against the rules. Add a short, kind note for the reporter. |
   | `warned` | A first, minor breach: rude, pushy, asked for a number too early |
   | `content_removed` | A photo or text broke the rules; remove it |
   | `verification_revoked` | The marital status or identity now looks false. They lose the badge and disappear from feeds. |
   | `suspended` | Money requests, scams, threats, harassment, a fake profile, escort or investment patterns, a repeat offender |

3. **Money or investment scams, threats or anything about a minor:** suspend first, then escalate to the
   admin on duty at once. Don't wait for the deadline.
4. Blocking is the member's own tool and works at once. You never need to "block for" someone.

### Support tickets

Console: **Support**. Tickets are numbered **SC-…**. The member was promised a reply within
`SUPPORT_RESPONSE_HOURS` (24).

- Reply in the member's language (Telugu or English). Keep it short and specific, one step at a time;
  many members are not confident with phones.
- Close the ticket only when the member's question is answered.
- Unanswered tickets escalate automatically to the named owner. Don't leave them for that.
- **Common answers:**
  - *"I didn't get the code."* WhatsApp is tried first, then SMS. Ask them to wait for the resend timer and
    check WhatsApp. After 5 wrong codes the number is locked for 15 minutes; it unlocks by itself.
  - *"Why am I not shown to anyone?"* People appear only when they are verified, active in the last
    14 days, have a complete Chapter Card, and are not paused (Me, then "Privacy and your data", then "Pause my account").
  - *"Why don't I see anyone?"* Filters are strict and mutual. Suggest widening the age band or the area
    under "Filters".
  - *"Delete my data."* Me, then "Delete my account". Everything is gone within 24 hours. You cannot delete
    for them from the console. The one exception: records of payments they made are kept for accounting,
    with nothing linking them to the person (Billing shows "Deleted account").
  - *"Send me my data."* Me, then "Privacy and your data", then "Get a copy of my data". It holds their
    profile, Chapter Card, matches, their own messages, requests and payments. It never holds other members'
    data or our internal moderation notes. Photo copies are sent on request.

### Payments, refunds and the reply guarantee

Console: **Billing**. Support may **extend** a plan; only admins may **refund**.

The policy is in `docs/billing/plan-terms.md`. Prices are ₹399 a month and ₹99 a week, GST included. During
the pilot Plus is free for everyone, so there is nothing to refund until paid plans start.

- **Reply guarantee.** The Reply guarantee table lists paid periods that qualify: at least 3 different verified,
  active people contacted in the first 14 days, and none of them replied. The extension field is pre-filled with
  one more period of the same plan (7 or 30 days); click Extend with the reason "reply guarantee". If the member
  asks for money back instead, an admin refunds that payment in full. Once per paid period, and the row
  disappears once applied. Members may raise it through a ticket. If they are not on the list, check the rules
  with them kindly, because a decline counts as a reply.
- **Refunds (admin).** Refund in full when:
  - they were charged twice, charged by mistake, or paid and Plus didn't start;
  - a renewal they didn't want was charged and they ask **within 48 hours** of it;
  - it is the reply guarantee and they chose money back.

  We don't refund part of a period otherwise. Explain that they keep Plus until it ends and that "Stop renewal"
  prevents the next charge. Enter the amount in rupees, or leave it empty to refund what is left. Always give a
  reason.
- **"I paid but didn't get Plus."** Search Billing by member id. If the payment shows `paid`, Plus is
  active, so ask them to reopen the app. If it shows `created`, the payment didn't finish and they weren't
  charged. If Razorpay shows a charge we don't have, escalate to an admin, who refunds it.
- **Cancel** is one tap for the member (Plans, then "Stop renewal"). Paid days are kept. Staff don't cancel
  on a member's behalf. Deleting an account stops renewal automatically; unused days are not refunded.
- **"Will I be charged without warning?"** No. The app sends a reminder 3 days before every monthly renewal,
  and the plan screen always shows the next date and amount.

### Feedback

Console: **Feedback**. Feedback is anonymous unless the member ticked "you may contact me". To reply to
those, open a support ticket conversation; never contact them outside the app. Share themes (not quotes
with member ids) at the weekly review.

## Admins

- **Staff accounts** (console: **Staff**). No one signs up for themselves.
  - **Add a person** with the smallest role that does the job: `reviewer` for the queue only, `support`, or
    `admin`. The console shows a one-time password **once**. Give it in person or by phone, never in a message
    that also has their email. At their first sign-in they set up an authenticator app and then choose their own
    password, so you never know a working one.
  - **Someone leaves:** Remove access the same day. The account is switched off, not deleted, because the audit log
    refers to it. Any open session ends within 5 minutes.
  - **Lost or new phone:** Reset authenticator. They set it up again at the next sign-in.
  - **Forgotten password:** Reset password, then give the new one-time password as above.
  - **Locked after 5 wrong attempts:** it unlocks by itself after 15 minutes, or click Unlock.
  - You can't change your own role or access; ask another admin. Keep at least two admins so one can help the
    other. Change your own password with "Change my password" at the top of the console.
- **Alerts.** These arrive in the team channel; see the response table below. After any change to the alert
  channel, use Operations, then **Send test alert**.
- **Health report.** Operations, then **Run today's report now**, if the 08:00 report did not arrive.

### Responding to alerts

| Alert | First step | Then |
| --- | --- | --- |
| OTP failures | Check the WhatsApp and SMS provider status pages. Try signing in on staging. | Tell the engineer. If SMS pumping is suspected (many numbers, one country prefix, one IP), the engineer tightens the limits. |
| Payment failures or webhook rejections | Check Razorpay status | Rejections usually mean a wrong webhook secret after a change. Tell the engineer. |
| Job backlog or failed jobs | Tell the engineer | Deletion jobs failing breaks the 24-hour promise. Treat it as urgent. |
| Disk over 80% | Tell the engineer the same day | Backups stop when the disk is full |
| Verification waiting over 48 hours | Reviewers clear the queue | Add reviewer hours |
| Reports overdue | Support handles them now | Check the rota |
| API down (uptime monitor) | Engineer on call | `docs/deploy.md`, Rollback |

## Escalation

| Situation | To whom | How fast |
| --- | --- | --- |
| Threat to someone's safety, anything about a minor, a credible scam in progress | Admin on duty, then the owner | At once, by phone |
| Police, court or lawyer requests for data | The owner, who then involves counsel. Never answer it yourself. | Same day |
| A possible data leak (a document seen by the wrong person, data in the wrong place) | The owner, under `docs/security/breach-response.md` | At once |
| Technical fault | Engineer on duty | Per the alerts table |
| Anything else you're unsure of | Admin on duty | Same day |

TODO(owner): fill in names and phone numbers for the admin on duty, the engineer on call and the owner.
Keep them in the team's private channel, not in this repository.
