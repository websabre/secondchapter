# Breach response runbook

For any suspected personal-data breach: unauthorised access, loss or disclosure of member data, verification
documents, chat, photos, phone numbers or payment records. When in doubt, treat it as a breach and start
here.

**Legal timelines are for counsel to confirm (TODO(counsel)).** Our working understanding, to be checked
before launch:

- **DPDP Act 2023 and Rules:** tell the Data Protection Board of India and each affected member without delay,
  then send the Board a detailed report within 72 hours.
- **CERT-In Directions (2022):** report certain cyber incidents to CERT-In within 6 hours of noticing them.

## Roles (fill in before launch: TODO(owner))

| Role | Who | Backup |
| --- | --- | --- |
| Incident lead (decides, keeps the timeline) | | |
| Technical lead (contain, investigate) | | |
| Counsel (legal notifications) | | |
| Member communications (support) | | |

## First hour

1. **Start a timeline** in a private document: what was seen, when, by whom. Write down every action, with
   its time in IST.
2. **Contain without destroying evidence:**
   - **Leaked or suspected keys:** rotate them now (see `docs/deploy.md` → "Rotating secrets"). That covers
     the JWT signing key, which signs every member out; the OTP pepper; the internal API key; the S3 keys;
     the Razorpay keys and webhook secret; and the WhatsApp token.
   - **Staff account compromised:** lock it. In the admin, set the account's lockout end; in Postgres, run
     `UPDATE staff.users SET lockout_end = 'infinity' WHERE email = ...`. Then review its audit trail:
     `SELECT * FROM audit_log WHERE actor = 'staff:<id>' ORDER BY at`.
   - **Member accounts compromised:** revoke their refresh tokens. Suspending through a report outcome signs
     them out.
   - **Public exposure of the admin endpoints or the database:** remove the api service's public domain in Railway
     (and the Postgres TCP proxy, if one is on), and keep the services running for forensics.
3. **Preserve evidence:**
   - export the API and admin logs (Loki or `docker compose logs`) for the window;
   - snapshot the server disk at the provider;
   - copy `audit_log` and `audit_log_ip` for the window.
   - Do not delete anything, even if it looks malicious.
4. **Call counsel.** Decide whether the CERT-In 6-hour clock applies.

## Within 24 hours

5. **Scope:** which data categories, how many members, which time window, and whether the data was
   encrypted:
   - verification documents and chat bodies are encrypted with keys held outside the database;
   - backups are encrypted to an offline key.
   - Use the audit log: every document view, admin action and staff sign-in is recorded with the staff IP.
6. **Notify members** as counsel advises:
   - in-app, through a notification and a banner (a WhatsApp template needs Meta approval: TODO);
   - in plain language, in Telugu and English;
   - saying what happened, what data, what we did, and what they should do. For example: be careful of
     calls asking for money, and change the phone PIN or UPI PIN if relevant.
7. **Notify the Board and CERT-In** through counsel, using the formats they require. Keep copies.

## Within 72 hours and after

8. Send the detailed report to the Board (counsel).
9. **Fix the root cause.** Add a test or an alert that would have caught it. Re-run the security checklist
   items it touched.
10. **Review within two weeks, without blame:**
    - the timeline;
    - what worked;
    - what to change in this runbook.
    Record the outcome in `docs/security/incidents/` (no member data in Git).

## Contacts (TODO(owner))

- Data Protection Board: portal or address, per counsel.
- CERT-In: incident reporting address, per counsel.
- Hosting provider security contact; Razorpay support; Meta (WhatsApp) support; Sentry.
