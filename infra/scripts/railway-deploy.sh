#!/usr/bin/env bash
# Redeploy Railway services with the settings they have now, and wait for each to finish.
#
#   RAILWAY_TOKEN=<project token> infra/scripts/railway-deploy.sh api
#   RAILWAY_TOKEN=<project token> infra/scripts/railway-deploy.sh admin backup
#
# RAILWAY_TOKEN is a project token: it names one project and one environment, so the script needs no IDs.
# Each service gets a fresh deployment (it pulls its image tag again and runs its pre-deploy command).
# A service that has never been deployed is skipped with a notice: it is not set up yet (the backup job
# stays that way until its offsite bucket and age key exist, docs/railway.md).
#
# Why not `railway redeploy`: with a project token the CLI answers "No deployment found for service" for a
# service that has one, and it reuses the previous deployment's settings. See docs/railway.md, "Found while building".
#
# Needs curl and jq. Optional: WAIT_SECONDS (default 600) per service.
set -euo pipefail

: "${RAILWAY_TOKEN:?RAILWAY_TOKEN must be a Railway project token}"
[ $# -gt 0 ] || { echo "usage: $0 <service> [service...]" >&2; exit 2; }
URL=${RAILWAY_GRAPHQL_URL:-https://backboard.railway.com/graphql/v2}
WAIT_SECONDS=${WAIT_SECONDS:-600}

gql() { # gql <query> [variables-json]
  local body out vars='{}'
  [ $# -lt 2 ] || vars=$2
  body=$(jq -nc --arg q "$1" --argjson v "$vars" '{query: $q, variables: $v}')
  out=$(curl -sS --fail-with-body --max-time 30 "$URL" -H "Project-Access-Token: $RAILWAY_TOKEN" \
    -H 'Content-Type: application/json' --data "$body") || { echo "Railway API call failed: $out" >&2; return 1; }
  if [ "$(jq '.errors // [] | length' <<<"$out")" != 0 ]; then
    echo "Railway API error: $(jq -c '.errors | map(.message)' <<<"$out")" >&2; return 1
  fi
  jq -c '.data' <<<"$out"
}

ctx=$(gql '{ projectToken { environmentId project { name services { edges { node { id name } } } } } }')
env_id=$(jq -r '.projectToken.environmentId' <<<"$ctx")
echo "Project $(jq -r '.projectToken.project.name' <<<"$ctx"), environment $env_id"

for name in "$@"; do
  sid=$(jq -r --arg n "$name" '.projectToken.project.services.edges[].node | select(.name == $n) | .id' <<<"$ctx")
  [ -n "$sid" ] || { echo "::error::No service called '$name' in this project"; exit 1; }

  inst=$(gql 'query($e: String!, $s: String!) { serviceInstance(environmentId: $e, serviceId: $s) { latestDeployment { id } } }' \
    "$(jq -nc --arg e "$env_id" --arg s "$sid" '{e: $e, s: $s}')")
  if [ "$(jq -r '.serviceInstance.latestDeployment.id // empty' <<<"$inst")" = "" ]; then
    echo "::notice::$name has never been deployed in this environment; skipped (not set up yet)."
    continue
  fi

  dep=$(gql 'mutation($e: String!, $s: String!) { serviceInstanceDeployV2(environmentId: $e, serviceId: $s) }' \
    "$(jq -nc --arg e "$env_id" --arg s "$sid" '{e: $e, s: $s}')" | jq -r '.serviceInstanceDeployV2')
  echo "$name: deployment $dep started"

  deadline=$((SECONDS + WAIT_SECONDS)); status=""
  while [ $SECONDS -lt $deadline ]; do
    status=$(gql 'query($id: String!) { deployment(id: $id) { status } }' "$(jq -nc --arg id "$dep" '{id: $id}')" \
      | jq -r '.deployment.status')
    case "$status" in
      SUCCESS) echo "$name: deployed"; break ;;
      FAILED|CRASHED|REMOVED|SKIPPED)
        echo "::error::$name: deployment $dep ended $status. Railway keeps the previous version running; see its deploy logs."
        exit 1 ;;
    esac
    sleep 10
  done
  [ "$status" = SUCCESS ] || { echo "::error::$name: deployment $dep still $status after ${WAIT_SECONDS}s"; exit 1; }
done
