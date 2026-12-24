#!/usr/bin/env bash
# What the applications run on (issue #16, ADR 0002), inside the resource group of the project:
#   - a container registry with no admin user and no anonymous pull;
#   - a managed identity for the applications, with the role AcrPull on that registry and nothing else;
#   - a managed identity for the migration job, with no role at all (issue #162): infra/database.sh makes it the
#     administrator of the database;
#   - a Log Analytics workspace with a daily cap;
#   - a Container Apps environment with the Consumption profile only (no fixed charge, scale to zero).
# It grants a role, so it runs with the sign-in of the owner, not with the identity of the pipeline.
# Safe to run again. Run infra/bootstrap.sh first.
#
#   az login && bash infra/platform.sh
set -euo pipefail
cd "$(dirname "$0")"
. ./common.sh

[ "$(az group exists --name "$RESOURCE_GROUP" | tr -d '\r')" = "true" ] || fail "run infra/bootstrap.sh first"

for namespace in Microsoft.App Microsoft.ContainerRegistry Microsoft.OperationalInsights Microsoft.ManagedIdentity; do
  state=$(az provider show --namespace "$namespace" --query registrationState --output tsv | tr -d '\r')
  if [ "$state" != "Registered" ]; then
    az provider register --namespace "$namespace" --wait
  fi
  echo "ok: resource provider $namespace registered"
done

az deployment group create --resource-group "$RESOURCE_GROUP" --name platform \
  --template-file platform.json --parameters location="$LOCATION" --output none

registry=$(az deployment group show --resource-group "$RESOURCE_GROUP" --name platform \
  --query properties.outputs.registry.value --output tsv | tr -d '\r')
echo "ok: registry $registry, pulled by the identity of the applications (AcrPull on the registry only)"
echo "ok: identity id-moto-rental-migrate for the migration job, with no role"
echo "ok: Container Apps environment $(az deployment group show --resource-group "$RESOURCE_GROUP" --name platform \
  --query properties.outputs.environment.value --output tsv | tr -d '\r'), Consumption profile only"
