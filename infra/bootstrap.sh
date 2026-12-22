#!/usr/bin/env bash
# Creates what must exist before any resource of the application (issue #13):
#   - the resource group, in the region of ADR 0002, with tags;
#   - a monthly budget on that group, with e-mail alerts at 50%, 80% and 100% of the amount.
# Safe to run again: it creates what is missing and updates what exists.
#
#   az login
#   bash infra/bootstrap.sh
#
# Settings, all optional (environment variables): RESOURCE_GROUP, LOCATION, BUDGET_NAME, BUDGET_AMOUNT,
# and BUDGET_EMAIL (default: the account signed in to the Azure CLI).
# The budget only warns. It does not stop any resource: the brake is infra/teardown.sh.
set -euo pipefail
cd "$(dirname "$0")"
. ./common.sh

BUDGET_EMAIL="${BUDGET_EMAIL:-$(az account show --query user.name --output tsv | tr -d '\r')}"
case "$BUDGET_EMAIL" in *@*) ;; *) fail "set BUDGET_EMAIL to the address that receives the alerts" ;; esac

az group create --name "$RESOURCE_GROUP" --location "$LOCATION" \
  --tags project=moto-rental-platform managed-by=infra-bootstrap --output none
echo "ok: resource group $RESOURCE_GROUP in $LOCATION"

# The start of a budget cannot move once it exists, so a second run keeps the one it finds.
start=$(az rest --method get --url "$BUDGET_URL" --query properties.timePeriod.startDate --output tsv 2> /dev/null | tr -d '\r' || true)
[ -n "$start" ] || start="$(date -u +%Y-%m-01)T00:00:00Z"

alert() { # name, percentage
  printf '"%s": {"enabled": true, "operator": "GreaterThanOrEqualTo", "threshold": %s, "thresholdType": "Actual", "contactEmails": ["%s"]}' "$1" "$2" "$BUDGET_EMAIL"
}
body=$(mktemp ./budget.XXXXXX.json)
trap 'rm -f "$body"' EXIT
cat > "$body" <<JSON
{"properties": {
  "category": "Cost", "amount": $BUDGET_AMOUNT, "timeGrain": "Monthly",
  "timePeriod": {"startDate": "$start", "endDate": "2036-12-01T00:00:00Z"},
  "notifications": { $(alert at50 50), $(alert at80 80), $(alert at100 100) }
}}
JSON
az rest --method put --url "$BUDGET_URL" --body "@$body" --headers "Content-Type=application/json" --output none
echo "ok: budget $BUDGET_NAME of $BUDGET_AMOUNT a month on $RESOURCE_GROUP, alerts at 50%, 80% and 100%"
