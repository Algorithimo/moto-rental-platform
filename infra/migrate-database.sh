#!/usr/bin/env bash
# Applies the migrations to the database of the published environment (issue #18) and gives the applications
# their role. It does not connect to the database: a runner of GitHub is not admitted by the firewall of the
# server, which accepts Azure only. It deploys the migration job (migration-job.json) with the image given,
# starts it, waits for the end and prints what the job wrote. The job signs in as the identity of the
# migrations, the administrator of the server, which has no role on any resource (issue #162); no password
# exists.
# Safe to run again: a migration already applied is skipped.
#
#   bash infra/migrate-database.sh <registry>.azurecr.io/moto-rental-migrator:<tag>
#
# Once, when the administrator of the database changes: PREVIOUS_ADMIN_IDENTITY=<name of the identity that
# owns the tables until then> puts that identity in the job too, and the job hands over what it owns.
set -euo pipefail
cd "$(dirname "$0")"
. ./common.sh

image="${1:?give the full name of the image of the migrator, registry and tag included}"
job_name="${JOB_NAME:-caj-moto-rental-migrate}"
workspace_name="${WORKSPACE_NAME:-log-moto-rental}"
database="${DATABASE:-motorcycle_rental}"   # another name exists to see the job fail on purpose
previous_admin="${PREVIOUS_ADMIN_IDENTITY:-}"
job_url="https://management.azure.com/subscriptions/$SUBSCRIPTION_ID/resourceGroups/$RESOURCE_GROUP/providers/Microsoft.App/jobs/$job_name"
api="api-version=2025-07-01"

database_host=$(az postgres flexible-server list --resource-group "$RESOURCE_GROUP" --query "[0].fullyQualifiedDomainName" --output tsv | tr -d '\r')
[ -n "$database_host" ] || fail "no PostgreSQL server in $RESOURCE_GROUP: run infra/database.sh"

az deployment group create --resource-group "$RESOURCE_GROUP" --name migration-job \
  --template-file migration-job.json --parameters image="$image" databaseHost="$database_host" databaseName="$database" \
  previousAdminIdentityName="$previous_admin" --output none
echo "ok: job $job_name runs $image"

# Read back from Azure: an identity left in the job by an older deploy would keep its rights in there.
carried=$(az containerapp job show --resource-group "$RESOURCE_GROUP" --name "$job_name" \
  --query "keys(identity.userAssignedIdentities)" --output tsv | tr -d '\r' | sed 's|.*/||' | sort | paste -sd ' ' -)
expected=$(printf '%s\n' id-moto-rental-app id-moto-rental-migrate $previous_admin | sort | paste -sd ' ' -)
[ "$carried" = "$expected" ] || fail "the job carries the identities '$carried' and should carry '$expected'"
echo "ok: the job carries $carried"

execution=$(az rest --method post --url "$job_url/start?$api" --query name --output tsv | tr -d '\r')
[ -n "$execution" ] || fail "the job did not start"
echo "ok: execution $execution started"

status=""
for _ in $(seq 1 80); do   # the job itself gives up after ten minutes
  status=$(az rest --method get --url "$job_url/executions?$api" --query "value[?name=='$execution'].properties.status | [0]" --output tsv | tr -d '\r')
  case "$status" in Succeeded|Failed|Stopped|Degraded) break ;; esac
  sleep 10
done

# What the job wrote reaches the workspace of the logs some minutes later; it is the only place to read
# why a migration failed, so it is worth the wait.
workspace=$(az monitor log-analytics workspace show --resource-group "$RESOURCE_GROUP" --workspace-name "$workspace_name" --query customerId --output tsv | tr -d '\r')
query=$(mktemp ./query.XXXXXX.json)
trap 'rm -f "$query"' EXIT
printf '{"query": "ContainerAppConsoleLogs_CL | where ContainerGroupName_s startswith \\"%s\\" | order by TimeGenerated asc | project Log_s"}' "$execution" > "$query"
read_log() {
  az rest --method post --url "https://api.loganalytics.azure.com/v1/workspaces/$workspace/query" --resource "https://api.loganalytics.io" \
    --body "@$query" --headers "Content-Type=application/json" --query "tables[0].rows[*][0]" --output tsv 2> /dev/null | tr -d '\r' || true
}
lines=""
for _ in $(seq 1 30); do
  lines=$(read_log)
  if [ "$status" = "Succeeded" ]; then
    if grep --quiet "reads and writes rows" <<< "$lines"; then break; fi
  elif [ -n "$lines" ]; then
    sleep 20   # a failure: give the last lines time to arrive too
    lines=$(read_log)
    break
  fi
  sleep 10
done
if [ -n "$lines" ]; then sed 's/^/  job: /' <<< "$lines"; else echo "the log of the job has not reached the workspace yet"; fi

[ "$status" = "Succeeded" ] || fail "the execution $execution of the job ended as '${status:-still running}'"
echo "ok: the migration job succeeded"
