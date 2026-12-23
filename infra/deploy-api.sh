#!/usr/bin/env bash
# Deploys one image of the API to its container app (issue #16) and prints the public URL on the last line.
# The pipeline runs it with its federated identity; it also runs by hand after 'az login'.
# The image must already be in the registry of the project. Run infra/platform.sh first.
#
#   bash infra/deploy-api.sh <registry>.azurecr.io/moto-rental-api:<tag>
set -euo pipefail
cd "$(dirname "$0")"
. ./common.sh

image="${1:?give the full name of the image, registry and tag included}"

az deployment group create --resource-group "$RESOURCE_GROUP" --name api \
  --template-file api.json --parameters image="$image" location="$LOCATION" --output none

az deployment group show --resource-group "$RESOURCE_GROUP" --name api \
  --query properties.outputs.url.value --output tsv | tr -d '\r'
