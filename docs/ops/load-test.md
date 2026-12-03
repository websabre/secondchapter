# Load test (M8)

**Pilot scale, as assumed** (TODO(owner): confirm; listed in open questions): 2,000 verified members across
Hyderabad and Visakhapatnam. 200 of them are active at the same moment, which is 10%, a busy evening. The
test also runs at twice that (400). The target comes from CLAUDE.md: API p95 under 400 ms for reads, and
fewer than 1% of requests failing.

## How to run

```bash
docker compose -f infra/docker-compose.yml --env-file infra/.env up -d --build
# 2,000 verified members with complete cards, half of them matched in pairs, plus a token file (Development only)
docker compose -f infra/docker-compose.yml --env-file infra/.env run --rm --no-deps -v "$PWD/tmp:/out" \
  -e Auth__AccessTokenMinutes=180 -e Jobs__Enabled=false api dotnet SecondChapter.Api.dll seed-load 2000 /out/tokens.txt
dotnet run -c Release --project apps/api/tools/SecondChapter.LoadTest -- http://localhost:8080 tmp/tokens.txt 200 120
```

Each virtual member behaves like the app, with 1–3 seconds of thinking between steps:

1. Opening the app: `me`, unread count, Today.
2. Matches and requests.
3. If matched: read the chat, and send a message on every other loop.
4. On every fifth loop: plans, notifications, and a like.

Rate limits stay on during the test.

The tool is a plain .NET console app (`apps/api/tools/SecondChapter.LoadTest`). No third-party load tool was
added.

## Results (2026-12-03)

Machine: the local compose stack on an Apple M5 laptop (10 cores), with Docker given 10 CPUs and 8 GB:
Postgres 17, Valkey 8, and the API in Release in its container. **This is not the production VPS.** Repeat
the test on staging once the server is chosen (M9).

### Run 1: failed and fixed

200 members, 120 s. 0.4% of requests failed with Postgres error `53300 too many clients`, and
`/v1/requests` p95 was 5 s.

Cause: each Npgsql pool defaults to 100 connections. The API pool, Hangfire's pool and the admin pool
together exceeded Postgres's `max_connections` of 100. Requests then queued for a connection or failed.

Fix: pools are now bounded and configurable:

- API: `Database:MaxPoolSize`, 40;
- Hangfire: `Database:JobsMaxPoolSize`, 10;
- admin: 10.

### Run 2: 200 members, 120 s, warm cache (today's suggestions already computed)

| Endpoint | Requests | p50 ms | p95 ms | p99 ms | Max ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| GET /v1/billing/plans | 850 | 9 | 18 | 27 | 48 |
| GET /v1/discovery/today | 4002 | 11 | 25 | 92 | 295 |
| GET /v1/matches | 4002 | 3 | 6 | 11 | 50 |
| GET /v1/matches/{id}/messages | 4002 | 2 | 4 | 7 | 33 |
| GET /v1/me | 4002 | 2 | 4 | 27 | 857 |
| GET /v1/notifications | 850 | 2 | 4 | 7 | 14 |
| GET /v1/notifications/unread-count | 4002 | 1 | 3 | 18 | 34 |
| GET /v1/requests | 4002 | 2 | 4 | 8 | 33 |
| POST /v1/discovery/{id}/like | 850 | 3 | 6 | 11 | 24 |
| POST /v1/matches/{id}/messages | 2046 | 4 | 7 | 12 | 105 |

All reads: p95 14 ms. Requests: 28608 in 127s (225.1/s). Failed: 0 (0.00%).

### Run 3: 400 members (2× pilot), 90 s, cold (all daily suggestions cleared first, so every first Today call computes)

| Endpoint | Requests | p50 ms | p95 ms | p99 ms | Max ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| GET /v1/billing/plans | 1284 | 9 | 23 | 31 | 37 |
| GET /v1/discovery/today | 6005 | 11 | 29 | 63 | 106 |
| GET /v1/matches | 6005 | 3 | 8 | 13 | 28 |
| GET /v1/matches/{id}/messages | 6005 | 2 | 4 | 8 | 18 |
| GET /v1/me | 6005 | 2 | 4 | 9 | 19 |
| GET /v1/notifications | 1284 | 1 | 5 | 8 | 17 |
| GET /v1/notifications/unread-count | 6005 | 1 | 3 | 6 | 15 |
| GET /v1/requests | 6005 | 2 | 6 | 10 | 30 |
| POST /v1/discovery/{id}/like | 1284 | 3 | 13 | 22 | 52 |
| POST /v1/matches/{id}/messages | 3127 | 4 | 9 | 16 | 30 |

All reads: p95 15 ms. Requests: 43009 in 98s (438.7/s). Failed: 0 (0.00%).

**Verdict: pass.** At twice pilot scale, every read's p95 is under 30 ms, with no failures. That leaves wide
headroom under the 400 ms target, even allowing for a slower VPS.
