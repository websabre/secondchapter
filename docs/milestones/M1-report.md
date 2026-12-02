# M1 — Promo site and concierge tools: status report

Spec: [M1.md](M1.md). Checkpoint: the page loads fast on a throttled 4G test, the form saves a test entry, the
admin shows it, and the consent text is stored with the entry.

## Checkpoint run (2026-12-02, local stack, recorded)

| Check | Result |
| --- | --- |
| Lighthouse, mobile, simulated slow 4G (150 ms RTT, 1.6 Mbps, 4× CPU slowdown) | Performance 100, Accessibility 100, Best practices 100, SEO 100 |
| First contentful paint, largest contentful paint, time to interactive | 0.9 s, 1.0 s, 1.0 s; 15 KiB transferred |
| Form in headless Chrome, Telugu UI, real Turnstile (test site key) → local API | Token received; user saw "ధన్యవాదాలు. మీరు జాబితాలో ఉన్నారు…" |
| Database row | Name, +91 number, city, `te`, consent v1, and the **exact Telugu consent text** stored |
| Admin console (seed admin: password, authenticator enrolment, then `/waitlist`) | Entry and phone shown; `waitlist.listed` audited with the staff IP |

The first Lighthouse run scored 90 (largest contentful paint 3.2 s), because Turnstile (about 250 KiB) loaded
with the page. It now loads only when the form comes near the screen or a field gets focus.

## What was built

- **Site** (`apps/web`):
  - sections: hero, the problem in three lines, Clear-to-Match in three steps, the ten-rule charter,
    the privacy and deletion promise, FAQ, an Android coming-soon badge and the footer;
  - every string in English and Telugu, with the toggle remembered on the device;
  - the waitlist form with Turnstile;
  - a WhatsApp share card (`og.png`) and a share link in each language;
  - the privacy page, marked as a **draft** for counsel;
  - Cloudflare Web Analytics, cookieless, only when a token is set;
  - `_headers` with a strict CSP, generated for each environment.
- **API:**
  - `POST /v1/waitlist`, with captcha, a per-IP rate limit, CORS for the site only, Indian mobiles only,
    no enumeration and stable error codes;
  - the consent text comes from `packages/contracts/consent/waitlist.v1.json`, which the site also uses.
- **Admin:**
  - a Waitlist page and CSV download for the support and admin roles;
  - the API re-checks the staff member and role on every call and audits each call with the staff IP;
  - the CSV is protected against spreadsheet formula injection.
- **Decisions applied:**
  - staff IPs in a separate, maskable table, with a retention job;
  - the staging admin reachable only over Tailscale.

## Tests

API: 78 unit and 29 API tests. Admin: 19. Site: 13. All pass.

## Demo script

1. `docker compose -f infra/docker-compose.yml --env-file infra/.env up -d --build`
2. `cd apps/web && npm run build && npx astro preview`, then open http://localhost:4321.
3. Press **తెలుగు**. Every section switches. Open the FAQ items.
4. Fill in the form with a test number and tick the consent box. The Turnstile test widget passes
   automatically. Submit, and you see the thank-you message.
5. Submit the same number again. You get the same answer and no duplicate row.
6. At http://localhost:8090, sign in as the seed admin and open **Waitlist**. The entry is there; open its
   consent to see the exact text. Press **Download CSV** and open the file in a spreadsheet; Telugu displays
   correctly.
7. Run `psql … -c "select a.action, i.ip from audit_log a join audit_log_ip i on i.audit_id = a.id order by a.id desc limit 5"`.
   It shows the listing and export with your IP.
8. Optional: run Lighthouse against http://localhost:4321 in Chrome DevTools, choosing Mobile.

## Not done

- **Real Turnstile keys, Cloudflare Pages project and Web Analytics token.** These need the owner's
  Cloudflare account. Locally, Cloudflare's test keys stand in.
- **Contact address in the footer.** Unknown; the footer says "Contact details coming soon".
- **The privacy policy text.** Only a factual draft, which counsel must review.
- **Retention period for waitlist entries.** An open question for counsel.
- **Deleting a waitlist entry from the admin console** when someone asks. For now this is done by hand.
  It is planned with the account-deletion work in M2 and M8.
- **Professional translation review** of all the Telugu copy.
