#!/usr/bin/env bash
# End-to-end smoke test against a running stack (local compose or staging).
#   infra/scripts/smoke.sh                                  # local defaults
#   API_URL=https://api-staging.example ADMIN_URL=https://admin-staging.example infra/scripts/smoke.sh
# Options:
#   EXPECT_VERSION=<v>  wait until /v1/status reports this version (proves a new deploy is live)
#   ADMIN_URL=""        skip admin checks (e.g. CI runner outside the admin IP allowlist)
# Exits non-zero on the first failure.
set -euo pipefail

API_URL="${API_URL:-http://localhost:8080}"
ADMIN_URL="${ADMIN_URL-http://localhost:8090}"
EXPECT_VERSION="${EXPECT_VERSION:-}"
RETRIES="${RETRIES:-30}"

pass() { printf '  ok   %s\n' "$1"; }
fail() { printf '  FAIL %s\n' "$1" >&2; exit 1; }

wait_for() {
  local url="$1" i
  for ((i = 1; i <= RETRIES; i++)); do
    if curl -fsS -o /dev/null "$url"; then return 0; fi
    sleep 2
  done
  return 1
}

echo "Smoke test: api=$API_URL admin=$ADMIN_URL"

wait_for "$API_URL/health/live" || fail "API /health/live did not come up"
pass "API live"

ready=$(curl -fsS "$API_URL/health/ready") || fail "API /health/ready not 200: $ready"
grep -q '"postgres":"Healthy"' <<<"$ready" || fail "API postgres not healthy: $ready"
grep -q '"redis":"Healthy"' <<<"$ready" || fail "API redis not healthy: $ready"
pass "API ready (postgres, redis)"

if [[ -n "$EXPECT_VERSION" ]]; then
  for ((i = 1; i <= RETRIES; i++)); do
    if curl -fsS "$API_URL/v1/status" | grep -q "\"version\":\"$EXPECT_VERSION\""; then break; fi
    sleep 5
  done
fi
status=$(curl -fsS "$API_URL/v1/status") || fail "GET /v1/status failed"
if [[ -n "$EXPECT_VERSION" ]]; then
  grep -q "\"version\":\"$EXPECT_VERSION\"" <<<"$status" || fail "expected version $EXPECT_VERSION, got: $status"
  pass "API is running version $EXPECT_VERSION"
fi
grep -q '"status":"ok"' <<<"$status" || fail "unexpected /v1/status: $status"
pass "API /v1/status -> $status"

code=$(curl -s -o /dev/null -w '%{http_code}' -H 'X-Internal-Key: guess' "$API_URL/admin/v1/ping")
[[ "$code" == "404" ]] || fail "admin endpoint reachable on public URL (HTTP $code)"
pass "admin endpoints hidden on public URL (404)"

openapi=$(curl -fsS "$API_URL/openapi/v1.json") || fail "OpenAPI document not served"
grep -q '"/v1/status"' <<<"$openapi" || fail "OpenAPI document missing /v1/status"
pass "OpenAPI published"

if [[ -z "$ADMIN_URL" ]]; then
  echo "  skip admin checks (ADMIN_URL empty)"
  echo "All smoke checks passed."
  exit 0
fi

wait_for "$ADMIN_URL/health/live" || fail "admin /health/live did not come up"
code=$(curl -s -o /dev/null -w '%{http_code}' "$ADMIN_URL/health/live")
[[ "$code" == "200" ]] || fail "admin /health/live answered HTTP $code, not 200 (a 302 means the probe hits the login)"
pass "admin live"

code=$(curl -s -o /dev/null -w '%{http_code}' "$ADMIN_URL/")
[[ "$code" == "302" ]] || fail "admin console did not redirect to login (HTTP $code)"
curl -fsS "$ADMIN_URL/account/login" | grep -q 'Sign in' || fail "admin login page not served"
pass "admin console behind login"

echo "All smoke checks passed."
