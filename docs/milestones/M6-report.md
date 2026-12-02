# M6 — Chat, notifications, safety and support: status report

Spec: [M6.md](M6.md), written from the spec backlog because the file was empty (please confirm). Covers FR-50,
FR-52, FR-60 and FR-90. Checkpoint: two matched members chat in real time with no paywall; a UPI id in an
early message is blocked with a warning; every notification opens its item; a report gets an outcome the
reporter sees; an unanswered ticket escalates.

## Checkpoint evidence (API tests against Postgres, Valkey and S3Mock; a real SignalR client)

| Check | Test |
| --- | --- |
| Real-time chat, no paywall | `Two_matches_chat_in_real_time_with_no_paywall_and_see_seen_receipts`: B is connected to `/v1/hubs/chat`; A sends; B receives it over SignalR. Then seen receipts. No plan or payment check exists on the chat path. |
| A UPI id in early chat is blocked with a warning | `A_upi_id_in_early_chat_is_blocked_with_a_reason_and_never_stored`: returns 422 `message_blocked`, reason `money_request`. Telegram gets `off_platform_contact`. Nothing is stored or delivered, and the audit records only the reason. Widget test: the app explains it in plain words. |
| Every notification opens its item | `Every_notification_opens_its_item_and_dormant_actors_send_none`: each like, match, message and reveal notification's target resolves to the match or request it names. An event from a dormant member creates no notification. Widget test: tapping a notification opens the match or the report outcome and marks it read. |
| A report gets an outcome the reporter sees | `A_report_gets_an_outcome_the_reporter_sees_within_24_hours`:<br>• the report is due within 24 hours;<br>• "also block" ends the match;<br>• support resolves it as "suspended";<br>• the reporter sees the outcome and gets a `report_outcome` notification;<br>• the suspended member is signed out;<br>• the decision is audited with the staff IP. |
| An unanswered ticket escalates | `An_unanswered_ticket_escalates_to_the_named_owner_and_a_reply_notifies_the_member`:<br>• the ticket gets a number `SC-00xxxx` and a 24-hour response time;<br>• the escalation job hands it to `Support:EscalationOwnerStaffId`;<br>• it appears in the escalated view;<br>• the staff reply notifies the member. |

## Also tested

- Sends are idempotent: the same `clientKey` returns the same message.
- Message bodies are encrypted at rest. The stored bytes don't contain the text, and the logs don't either.
- Investment talk is delivered with a "be careful" warning and becomes an automatic report.
- After name and phone are shared (rung 3), money talk is flagged rather than blocked.

## Built

- **Chat (FR-50):**
  - REST to send and list messages, with seen receipts;
  - a SignalR hub with a Redis/Valkey backplane (pushes messages, seen events and notifications);
  - bodies encrypted with `Messages:Keys`.
- **Early-chat rules (before rung 3):** money requests, UPI or bank details and off-platform handles are blocked. Investment and escort patterns are flagged into the reports queue.
- **Notifications (FR-52):**
  - only from live actors, and only to active members;
  - each names its target;
  - hooked into likes, matches, reveals, number requests, verification and photo decisions, report outcomes and support replies;
  - push (FCM) is a stub until confirmed.
- **Reports (FR-60):**
  - reasons, with an optional block;
  - due within 24 hours;
  - an admin queue with overdue marking and the flagged message;
  - outcomes (no action, warned, content removed, badge revoked, suspended);
  - new `Suspended` member status.
- **Support (FR-90):**
  - ticket numbers from a database sequence and a stated response time;
  - a thread for each ticket;
  - escalation every 15 minutes to a named owner;
  - admin pages for reports and support.
- **App:**
  - chat with a safety tip, plain-language block reasons, warnings and live updates;
  - notification bell with an unread count;
  - report sheet, my reports, support.

## Tests

API: 158 unit and 104 API tests. Admin: 30. Mobile: 42 widget tests.

## Demo script

1. Rebuild the stack, then sign in two matched members on two emulators (see the M5 demo).
2. **Matches** → **Chat**. The safety tip shows. Send "Hello" and it arrives on the other phone at once. When
   the other phone opens the chat, it shows "Seen".
3. Send "my upi is ravi@okaxis". It is not sent, and the reason is shown.
4. Tap the bell. Each notification opens its match or request.
5. Phone B: **Report** → "Asked for money or a scam", with "Also block". In the console, open **Reports**,
   choose "Warned the member" and save. Phone B: **My reports** shows the outcome, and the bell shows it too.
6. Phone A: under **Me**, choose **Help and support**, then send a question. It shows "Ticket SC-00…" and the
   response time. In the console, open **Support** and reply; the phone gets a notification.
7. To see escalation: set `SUPPORT_ESCALATION_OWNER_STAFF_ID`, move the ticket's `response_due_at` into the
   past in `psql`, and wait for the 15-minute job (or trigger `support-escalation` in Hangfire). The ticket
   appears under "Escalated".

## Not done

- **Push notifications (FCM).** Not confirmed (open question). The app gets notifications live while open,
  and through the bell.
- **Email or WhatsApp to the escalation owner.** No outbound email provider exists. The console's escalated
  view is the alert for now.
- **A support-side tool to look up a member** and see their reports and tickets.
- **Typing indicators and attachments in chat.** Not in the spec.
- **"Message" entries in the request tracker.** Messages carry their own sent/seen status in the chat
  instead.
