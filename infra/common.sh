#!/usr/bin/env bash
# Shared by bootstrap.sh and teardown.sh. Nothing here identifies an account: the subscription is the one
# the Azure CLI is signed in to, and the address of the alerts comes from the environment or from that sign-in.

RESOURCE_GROUP="${RESOURCE_GROUP:-rg-moto-rental}"
LOCATION="${LOCATION:-northcentralus}"          # ADR 0002, changed by #18: the free trial cannot create PostgreSQL in East US 2
BUDGET_NAME="${BUDGET_NAME:-budget-moto-rental}"
BUDGET_AMOUNT="${BUDGET_AMOUNT:-10}"            # US dollars a month, chosen by the owner on 2026-12-22
BUDGET_API="2023-05-01"

fail() { echo "FAIL: $*" >&2; exit 1; }

command -v az > /dev/null || fail "the Azure CLI (az) is not installed or not on the PATH"
SUBSCRIPTION_ID=$(az account show --query id --output tsv 2> /dev/null | tr -d '\r') \
  || fail "not signed in: run 'az login' first"
[ -n "$SUBSCRIPTION_ID" ] || fail "not signed in: run 'az login' first"

# A full URL, so that Git Bash on Windows does not rewrite a path that starts with a slash.
BUDGET_URL="https://management.azure.com/subscriptions/$SUBSCRIPTION_ID/resourceGroups/$RESOURCE_GROUP/providers/Microsoft.Consumption/budgets/$BUDGET_NAME?api-version=$BUDGET_API"
