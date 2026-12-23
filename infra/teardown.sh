#!/usr/bin/env bash
# Removes everything the project has on Azure: the budget and the resource group with all it holds.
# One command, and it waits until nothing is left.
#
#   bash infra/teardown.sh          asks for the name of the group before deleting
#   bash infra/teardown.sh --yes    does not ask
set -euo pipefail
cd "$(dirname "$0")"
. ./common.sh

if [ "$(az group exists --name "$RESOURCE_GROUP" | tr -d '\r')" != "true" ]; then
  echo "ok: resource group $RESOURCE_GROUP does not exist; nothing to remove"
  exit 0
fi

echo "This deletes the resource group $RESOURCE_GROUP and these resources:"
az resource list --resource-group "$RESOURCE_GROUP" --query "[].{name:name, type:type}" --output table
if [ "${1:-}" != "--yes" ]; then
  read -r -p "Type the name of the resource group to confirm: " answer
  [ "$answer" = "$RESOURCE_GROUP" ] || fail "not confirmed; nothing was deleted"
fi

az rest --method delete --url "$BUDGET_URL" --output none 2> /dev/null || true
az group delete --name "$RESOURCE_GROUP" --yes --output none

[ "$(az group exists --name "$RESOURCE_GROUP" | tr -d '\r')" = "false" ] || fail "the resource group still exists"
# A Container Apps environment can keep its infrastructure in a group of its own, named after this one (#16).
managed=$(az group list --query "[?contains(name, '$RESOURCE_GROUP')].name" --output tsv | tr -d '\r')
[ -z "$managed" ] || fail "resource groups left: $managed"
left=$(az resource list --tag project=moto-rental-platform --query "length(@)" --output tsv | tr -d '\r')
[ "$left" = "0" ] || fail "$left resources with the tag of the project are left in the subscription"
echo "ok: resource group $RESOURCE_GROUP removed; no resource of the project is left"
