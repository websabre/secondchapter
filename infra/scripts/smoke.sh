#!/usr/bin/env bash
# End-to-end smoke test against a running stack (local compose or staging).
#   infra/scripts/smoke.sh                                  # local defaults
#   API_URL=https://api-staging.example ADMIN_URL=https://admin-staging.example infra/scripts/smoke.sh
# Exits non-zero on the first failure.
set -euo pipefail

API_URL="${API_URL:-http://localhost:8080}"
ADMIN_URL="${ADMIN_URL:-http://localhost:8090}"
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

status=$(curl -fsS "$API_URL/v1/status") || fail "GET /v1/status failed"
grep -q '"status":"ok"' <<<"$status" || fail "unexpected /v1/status: $status"
pass "API /v1/status -> $status"

code=$(curl -s -o /dev/null -w '%{http_code}' -H 'X-Internal-Key: guess' "$API_URL/admin/v1/ping")
[[ "$code" == "404" ]] || fail "admin endpoint reachable on public URL (HTTP $code)"
pass "admin endpoints hidden on public URL (404)"

curl -fsS "$API_URL/openapi/v1.json" | grep -q '"/v1/status"' || fail "OpenAPI document missing /v1/status"
pass "OpenAPI published"

wait_for "$ADMIN_URL/health/live" || fail "admin /health/live did not come up"
pass "admin live"

code=$(curl -s -o /dev/null -w '%{http_code}' "$ADMIN_URL/")
[[ "$code" == "302" ]] || fail "admin console did not redirect to login (HTTP $code)"
curl -fsS "$ADMIN_URL/account/login" | grep -q 'Sign in' || fail "admin login page not served"
pass "admin console behind login"

echo "All smoke checks passed."
