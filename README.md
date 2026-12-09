# Second Chapter (working name)

Matchmaking for people in India seeking a second marriage. Product brief and spec: [docs/brief.md](docs/brief.md),
[docs/spec.md](docs/spec.md). Engineering rules: [CLAUDE.md](CLAUDE.md).

| Path | What |
| --- | --- |
| `apps/api` | ASP.NET Core (.NET 10 LTS) modular monolith: Domain, Application, Infrastructure, ServiceDefaults, Api |
| `apps/admin` | Blazor Server staff console (own container, internal network, email + password + mandatory TOTP) |
| `apps/web` | Astro + Tailwind single-page promo site (static, Telugu/English), for Cloudflare Pages |
| `apps/mobile` | Flutter Android app (Telugu/English, Hindi-ready, large-text theme) |
| `packages/contracts` | OpenAPI contract, checked against the running API by a test |
| `infra` | Local docker-compose, Railway service variables (`infra/railway`), backup image, smoke and restore scripts |
| `docs` | Spec, architecture, deploy runbook, open questions, changelog |

## Prerequisites

.NET SDK 10.0.4xx (pinned in `global.json`), Docker, Node 22+, Flutter 3.50 with the Android SDK.

## Run everything locally

```bash
cp infra/env/local.env.example infra/.env
docker compose -f infra/docker-compose.yml --env-file infra/.env up -d --build
infra/scripts/smoke.sh
```

- API: http://localhost:8080/v1/status · OpenAPI: http://localhost:8080/openapi/v1.json
- Admin: http://localhost:8090 (seed admin from `infra/.env`; you will be asked to set up an authenticator app)
- Postgres on 127.0.0.1:5440, Valkey on 127.0.0.1:6380 (non-default ports to avoid clashes)

**Trying it by hand:** [docs/local-testing.md](docs/local-testing.md). It lists the demo members, who sign in with
code `123456` (Development only), and the admin console sign-in.

Promo site: `cd apps/web && npm ci && npm run dev`.
Mobile (emulator talks to the host as 10.0.2.2): `cd apps/mobile && flutter run --dart-define=API_BASE_URL=http://10.0.2.2:8080 --dart-define=APP_ENV=local`.

## Tests

```bash
dotnet test apps/api/SecondChapter.slnx          # unit + API tests (Testcontainers: needs Docker)
dotnet test apps/admin/SecondChapter.Admin.slnx  # staff sign-in flows (Testcontainers)
(cd apps/web && npm run build && npm test)
(cd apps/mobile && flutter analyze --fatal-infos && flutter test)
```

If an intended API change alters the contract: `UPDATE_CONTRACTS=1 dotnet test apps/api/SecondChapter.slnx`, then commit
`packages/contracts/openapi/v1.json`.

## Deploy

Push to `main` → GitHub Actions tests, pushes images to GHCR, redeploys the Railway staging services and
smoke-tests the deployed version. Production is a manual, second-person-approved release. Hosting:
[docs/railway.md](docs/railway.md); runbook: [docs/deploy.md](docs/deploy.md).
