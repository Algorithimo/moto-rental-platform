#!/usr/bin/env bash
# The database (issue #18, ADR 0002), inside the resource group of the project:
#   - one PostgreSQL flexible server, B1MS with 32 GB (the smallest of both), no high availability;
#   - sign-in with Microsoft Entra tokens only: the server has no password, so there is none to keep;
#   - the identity of the migrations as its administrator (the migration job signs in as it; issue #162).
#     Another administrator is left as it is: infra/remove-database-administrator.sh removes one;
#   - one database, and the firewall rule that admits Azure services (the applications and the migration job;
#     a runner of GitHub is not admitted).
# Safe to run again. Run infra/bootstrap.sh and infra/platform.sh first.
#
#   az login && bash infra/database.sh
set -euo pipefail
cd "$(dirname "$0")"
. ./common.sh

ADMIN_IDENTITY="${ADMIN_IDENTITY:-id-moto-rental-migrate}"
# The database may have to live in another region than the rest: a region can refuse the service to a
# subscription or have no capacity for the size (issue #18).
existing=$(az postgres flexible-server list --resource-group "$RESOURCE_GROUP" --query "[0].location" --output tsv 2> /dev/null | tr -d '\r' | tr -d ' ' | tr '[:upper:]' '[:lower:]')
DATABASE_LOCATION="${DATABASE_LOCATION:-${existing:-$LOCATION}}"
admin_principal=$(az identity show --resource-group "$RESOURCE_GROUP" --name "$ADMIN_IDENTITY" --query principalId --output tsv 2> /dev/null | tr -d '\r') \
  || fail "the identity $ADMIN_IDENTITY does not exist: run infra/platform.sh first"
[ -n "$admin_principal" ] || fail "the identity $ADMIN_IDENTITY does not exist: run infra/platform.sh first"

state=$(az provider show --namespace Microsoft.DBforPostgreSQL --query registrationState --output tsv | tr -d '\r')
[ "$state" = "Registered" ] || az provider register --namespace Microsoft.DBforPostgreSQL --wait
echo "ok: resource provider Microsoft.DBforPostgreSQL registered"

az deployment group create --resource-group "$RESOURCE_GROUP" --name database \
  --template-file database.json --parameters location="$DATABASE_LOCATION" adminIdentityName="$ADMIN_IDENTITY" adminPrincipalId="$admin_principal" --output none

host=$(az deployment group show --resource-group "$RESOURCE_GROUP" --name database \
  --query properties.outputs.host.value --output tsv | tr -d '\r')
echo "ok: PostgreSQL server $host, Microsoft Entra sign-in only, administrator $ADMIN_IDENTITY"
