#!/usr/bin/env bash
# Smoke test of a deploy of the API (issue #17): is the revision just deployed usable?
# It fails when:
#   - the container app does not run the image given;
#   - the newest revision is not ready within two minutes (the old one would go on answering at the public URL);
#   - the health endpoint of that revision, asked at the address of the revision itself, does not answer 200;
#   - the public URL does not answer 200 on the health endpoint, on the readiness endpoint (which asks the
#     database, issue #18) and on Swagger.
# Broad coverage belongs to the tests; this only says whether the deploy can be used.
#
#   bash infra/smoke-test-api.sh <registry>.azurecr.io/moto-rental-api:<tag>
#
# HEALTH_PATH (default /health) exists to see this script fail on purpose.
set -euo pipefail
cd "$(dirname "$0")"
. ./common.sh

image="${1:?give the full name of the image that was deployed}"
health="${HEALTH_PATH:-/health}"
app_name="${APP_NAME:-ca-moto-rental-api}"
app_url="https://management.azure.com/subscriptions/$SUBSCRIPTION_ID/resourceGroups/$RESOURCE_GROUP/providers/Microsoft.App/containerApps/$app_name"
api="api-version=2025-07-01"

read_app() { az rest --method get --url "$app_url?$api" --query "$1" --output tsv | tr -d '\r'; }

running=$(read_app "properties.template.containers[0].image")
[ "$running" = "$image" ] || fail "the app runs $running, expected $image"
echo "ok: the app runs $image"

revision=""
for _ in $(seq 1 24); do
  latest=$(read_app "properties.latestRevisionName")
  ready=$(read_app "properties.latestReadyRevisionName")
  if [ -n "$latest" ] && [ "$latest" = "$ready" ]; then revision="$latest"; break; fi
  sleep 5
done
[ -n "$revision" ] || fail "the newest revision ($latest) is not ready; the ready one is still $ready"
echo "ok: revision $revision is ready"

revision_host=$(az rest --method get --url "$app_url/revisions/$revision?$api" --query "properties.fqdn" --output tsv | tr -d '\r')
public_host=$(read_app "properties.configuration.ingress.fqdn")
[ -n "$revision_host" ] && [ -n "$public_host" ] || fail "could not read the addresses of the app"

check() {   # label, url, expected status; a start from zero replicas takes some seconds
  status=""
  for _ in $(seq 1 20); do
    status=$(curl --silent --output /dev/null --write-out '%{http_code}' --max-time 30 "$2" || true)
    if [ "$status" = "$3" ]; then echo "ok: $1 $status"; return 0; fi
    sleep 6
  done
  fail "$1 answered $status, expected $3 ($2)"
}

check "$health of revision $revision" "https://$revision_host$health" 200
check "/health at the public URL" "https://$public_host/health" 200
check "/health/ready at the public URL (the database answers)" "https://$public_host/health/ready" 200
check "/swagger/index.html at the public URL" "https://$public_host/swagger/index.html" 200
echo "https://$public_host"
