# M3 — Verification (Clear-to-Match): status report

Spec: [M3.md](M3.md) (FR-10 to FR-14, FR-100). Checkpoint: the full path from upload to badge, then deletion of
the file proven in storage; reviewer access is logged; no document content appears in any log.

## Checkpoint run (2026-12-02, local stack, recorded)

The member side ran through the public API and the reviewer side through the real admin console: the seed admin
signed in with password and authenticator code, claimed the case, opened the document, then approved. The PDF
carried a unique marker string.

| Check | Result |
| --- | --- |
| Upload → submit → queue → claim → document → approve | All steps OK. The reviewer received byte-identical content with `Cache-Control: no-store`. |
| Badge | `/v1/me` returns `verification: {status: approved, clearToMatch: true}` |
| File deleted, proven in storage | The Hangfire job ran after approval. The document row is `deleted = true` and `deletion_verified_at` is set. An `HTTP HEAD` on the object in storage returns **404**. The audit record `verification.document.deleted … verified=true` is present. |
| Reviewer access logged | Every `viewed`, `document.viewed`, `ocr_viewed`, `claimed` and `approved` record is audited with the staff actor and IP. Member steps carry no IP. |
| No document content in any log | The marker appeared in **0** log lines from the api, admin, s3 and postgres containers. API tests also assert it is absent from every log event and every audit detail. |
| Storage holds only ciphertext | The API test reads the raw object: it starts with `SCD1` and does not contain the marker. |

## What was built

- **State machine:** not started, submitted, in review, approved or rejected, appealed, revoked. I added
  **info_requested** (see below). Optimistic concurrency stops two reviewers deciding the same case at once.
- **Documents:**
  - JPEG, PNG or PDF up to 10 MB, with the file signature checked against the declared type;
  - AES-256-GCM envelope encryption in the app: a fresh key per document, wrapped by a master key, with key
    ids so keys can rotate;
  - stored in any S3-compatible service under random object names; S3Mock locally.
- **ID and selfie check:** sits behind `IIdentityCheckProvider` (a fake for now), with 3 attempts. After a
  failure the member can ask a person to check instead, by adding an ID photo and a selfie (FR-10).
- **OCR assist:** behind `IDocumentOcr`. Hints are computed only for the reviewer's screen and are never
  stored or logged. No provider yet.
- **Reviewer queue** in the admin console:
  - oldest first;
  - documents are visible only to the reviewer who has claimed the case;
  - approve, reject with a reason code and message, request more information, revoke (admin);
  - documents are served through a pass-through with `no-store` and a sandboxed CSP.
- **Member side:** a consent for verification, the claim, the check, the upload, submission, the outcome
  with the reason in plain words, and an appeal. Every verification screen runs under Android's FLAG_SECURE.
- **Deletion (FR-13):**
  - on approval, immediately;
  - on rejection, after the appeal window (30 days, placeholder). Changed 2026-12-05: deleted at once, and an appeal needs a fresh upload;
  - replaced documents straight away;
  - an hourly sweep, which also removes stray objects;
  - account deletion erases files first.

  Every deletion is checked against storage.
- **Revocation (FR-14):** on a report (support or admin, through the API), or automatically when a verified
  member changes their name, gender or date of birth. The badge is removed until re-review.

## Spec change I made (please confirm)

**`info_requested` state.** The spec lists "request more info" as an action but has no state for it. After
the request, the member sees the message, can replace the document and submits again.

## Tests

API: 118 unit and 75 API tests. Admin: 25. Mobile: 21 widget tests. Web: 13.

## Demo script

1. `docker compose -f infra/docker-compose.yml --env-file infra/.env up -d --build`. This includes S3Mock;
   the identity provider is in test mode.
2. In the app on the emulator, sign in. Then on Home, tap **Get your Clear-to-Match badge** → agree →
   **Widowed** → **Start the check** → **Simulate: check passed** → **Choose a PDF** → **Send for review**.
3. Try a screenshot on the verification screen. Android blocks it (FLAG_SECURE).
4. At http://localhost:8090, open **Verification queue** and the new case. No documents show yet. Press
   **Start reviewing this case**, then **Open PDF**.
5. Choose **Reject** with "Document can't be read" and a message. In the app: the reason and the message
   appear. Tap **Appeal**.
6. Back in the console, the case is "Appealed". Start reviewing it and **Approve**. The app shows
   "You are verified" and the badge on Home.
7. In `psql`: `select deletion_verified_at from verification_documents order by uploaded_at desc limit 1`
   is set, and `curl -I localhost:9090/verification-docs/<storage_key>` returns 404.
8. Run `select action, i.ip from audit_log a left join audit_log_ip i on i.audit_id = a.id where action like 'verification.%' order by a.id desc limit 10`.
9. In the app, change the date of birth on the identity screen. Verification becomes "Please verify
   again" with the reason "identity_changed".

## Not done (and why)

- **A real ID and selfie-liveness provider.** None is chosen. The fake provider is refused in Production, so
  verification reports "not available" there.
- **OCR provider.** None is chosen. Self-hosted Tesseract would keep documents in India; a cloud service may
  not.
- **Retention window for rejected documents.** 30 days is a placeholder for counsel.
- **Key management.** Master keys come from environment secrets. KMS or Vault is planned for M8.
- **Support's revoke screen.** The API allows it; the reports screen comes in M6. In the console today,
  only admins can revoke.
- **Lifecycle rule on the production bucket.** It is documented in deploy.md as a backstop. Applying it is
  an owner action per provider.
- **Annual re-verification and the e-Courts lookup.** FR-112 is Later.
