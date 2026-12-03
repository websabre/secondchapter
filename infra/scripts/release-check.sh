#!/usr/bin/env bash
# Automated release checklist (M8). Run before every release; CI runs the same steps on main.
#   infra/scripts/release-check.sh                     # everything that can be automated, locally (needs Docker)
#   API_URL=https://api-staging.example infra/scripts/release-check.sh   # plus the smoke test against a deployment
# Options: PREVIOUS_MIGRATION=<id> (default: the one before the newest), SKIP_MOBILE=1, SKIP_WEB=1.
# CLAUDE.md release checklist -> where it is proven:
#   login and OTP        -> API tests Auth/* (OTP hashing, expiry, lock, limits, refresh rotation) + app sign-in tests
#   message history      -> API tests Messaging/* (history, idempotent send, encryption at rest) + app chat tests
#   photo upload         -> API tests Profile/* (EXIF strip, blur, moderation) + app profile tests
#   payment              -> API tests Billing/* (success, failure, refund, replayed webhook)
#   restore from backup  -> docs/ops/restore-drills.md must show a PASS in the last 35 days (infra/scripts/restore-drill.sh)
set -uo pipefail
root=$(cd "$(dirname "$0")/../.." && pwd)
cd "$root"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" PATH="$HOME/.dotnet:$HOME/.dotnet/tools:$PATH"
results=()
failed=0
step() {
  local name="$1"; shift
  printf '\n== %s\n' "$name"
  local log; log=$(mktemp)
  if "$@" >"$log" 2>&1; then results+=("PASS  $name"); tail -3 "$log"
  else results+=("FAIL  $name"); failed=1; tail -30 "$log"; fi
  rm -f "$log"
}

api_tests() { dotnet test apps/api/SecondChapter.slnx -c Release; }
admin_tests() { dotnet test apps/admin/SecondChapter.Admin.slnx -c Release; }
contract() { git diff --exit-code packages/contracts/openapi/v1.json; }
web() { (cd apps/web && npm ci --silent && npm run build && npm test); }
mobile() { (cd apps/mobile && flutter pub get >/dev/null && flutter analyze --fatal-infos && flutter test); }
vulnerable() {
  local out
  out=$(dotnet list apps/api/SecondChapter.slnx package --vulnerable --include-transitive 2>&1; dotnet list apps/admin/SecondChapter.Admin.slnx package --vulnerable --include-transitive 2>&1)
  echo "$out" | grep -E "has the following vulnerable|>" || true
  ! echo "$out" | grep -q "has the following vulnerable packages"
}
web_audit() { (cd apps/web && npm audit --omit=dev --audit-level=high); }
secrets() {
  # Patterns that must never be committed. .env.example files hold empty values only.
  ! git grep -nIE '(rzp_live_[A-Za-z0-9]{6,}|-----BEGIN [A-Z ]*PRIVATE KEY-----|AGE-SECRET-KEY-1|AKIA[0-9A-Z]{16}|xox[bp]-[0-9A-Za-z-]{10,}|sntrys_[A-Za-z0-9]{20,})' -- . ':!infra/scripts/release-check.sh'
}
migrations() {
  # Clean database: all migrations. Previous release: migrate to PREVIOUS_MIGRATION first, then to the newest.
  local all prev cs
  all=$(ls apps/api/src/SecondChapter.Infrastructure/Persistence/Migrations/ | grep -E '^[0-9]{14}_.*\.cs$' | grep -v Designer | sed 's/\.cs$//' | sort)
  prev="${PREVIOUS_MIGRATION:-$(echo "$all" | tail -2 | head -1)}"
  docker rm -f sc-release-pg >/dev/null 2>&1
  docker run -d --name sc-release-pg -e POSTGRES_PASSWORD=release -p 127.0.0.1:55432:5432 postgres:17-alpine >/dev/null || return 1
  for _ in $(seq 1 30); do docker exec sc-release-pg pg_isready -U postgres >/dev/null 2>&1 && break; sleep 1; done; sleep 2
  local rc=0
  for db in clean previous; do
    docker exec sc-release-pg psql -U postgres -c "CREATE DATABASE $db" >/dev/null
    cs="Host=127.0.0.1;Port=55432;Database=$db;Username=postgres;Password=release"
    if [[ $db == previous ]]; then
      echo "previous release at $prev"
      dotnet ef database update "$prev" -p apps/api/src/SecondChapter.Infrastructure -s apps/api/src/SecondChapter.Api --connection "$cs" >/dev/null || rc=1
    fi
    dotnet ef database update -p apps/api/src/SecondChapter.Infrastructure -s apps/api/src/SecondChapter.Api --connection "$cs" >/dev/null || rc=1
    echo "$db: $(docker exec sc-release-pg psql -U postgres -d $db -At -c 'SELECT max(migration_id) FROM __ef_migrations_history')"
  done
  docker rm -f sc-release-pg >/dev/null
  return $rc
}
restore_drill_recent() {
  local last
  last=$(grep -E '\| PASS \|' docs/ops/restore-drills.md 2>/dev/null | tail -1 | sed -E 's/^\| ([0-9-]+)T.*/\1/')
  [[ -n "$last" ]] || { echo "no PASS in docs/ops/restore-drills.md"; return 1; }
  local age=$(( ( $(date -u +%s) - $(date -u -j -f %Y-%m-%d "$last" +%s 2>/dev/null || date -u -d "$last" +%s) ) / 86400 ))
  echo "last PASS $last ($age days ago)"
  [[ $age -le 35 ]]
}
smoke() { API_URL="$API_URL" ADMIN_URL="${ADMIN_URL-}" infra/scripts/smoke.sh; }

step "API: unit and API tests (login/OTP, messages, photos, payments, deletion)" api_tests
step "Admin console tests" admin_tests
step "OpenAPI contract matches the code" contract
step "Migrations: clean database and from the previous release" migrations
step "No known-vulnerable NuGet packages" vulnerable
step "No secrets in Git" secrets
step "Restore drill passed in the last 35 days" restore_drill_recent
[[ -z "${SKIP_WEB:-}" ]] && step "Promo site: check, build, tests" web && step "Promo site: npm audit (high)" web_audit
[[ -z "${SKIP_MOBILE:-}" ]] && step "Mobile: analyze and widget tests (incl. accessibility)" mobile
[[ -n "${API_URL:-}" ]] && step "Smoke test $API_URL" smoke

printf '\n== Release check summary\n'
printf '  %s\n' "${results[@]}"
cat <<'MANUAL'

Manual, on a real phone against staging (tick in the release PR):
  [ ] Sign in with a real WhatsApp OTP (and SMS fallback once DLT is live); autofill works
  [ ] Open an existing chat: full history loads; send and receive in real time
  [ ] Upload a photo from the camera; the blurred copy shows; FLAG_SECURE blocks screenshots on photo screens
  [ ] Razorpay test payment with UPI (success@razorpay) and a failure (failure@razorpay); refund from the console
  [ ] TalkBack pass on sign-in, Today, a match, chat and the plan screen; Telugu at the largest font size
MANUAL
exit $failed
