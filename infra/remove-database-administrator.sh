#!/usr/bin/env bash
# Takes an identity out of the administrators of the database (issue #162). It is a step of its own, apart
# from infra/database.sh, because it cannot be undone by running that script again: the service drops the
# role of the identity in the server, and refuses while the role owns or granted something. Before it, the
# migration job must have run with PREVIOUS_ADMIN_IDENTITY (infra/migrate-database.sh), which hands over what
# the identity owns and says in its log whether something is left.
# Safe to run again: an identity that is not an administrator is left alone.
#
#   az login && bash infra/remove-database-administrator.sh id-moto-rental-deploy
set -euo pipefail
cd "$(dirname "$0")"
. ./common.sh

removed="${1:?give the name of the identity that stops being an administrator}"
ADMIN_IDENTITY="${ADMIN_IDENTITY:-id-moto-rental-migrate}"
[ "$removed" != "$ADMIN_IDENTITY" ] || fail "$ADMIN_IDENTITY is the administrator the migration job signs in as"

server=$(az postgres flexible-server list --resource-group "$RESOURCE_GROUP" --query "[0].name" --output tsv | tr -d '\r')
[ -n "$server" ] || fail "no PostgreSQL server in $RESOURCE_GROUP"
administrators() { az postgres flexible-server microsoft-entra-admin list --resource-group "$RESOURCE_GROUP" --server-name "$server" --query "$1" --output tsv | tr -d '\r'; }

[ -n "$(administrators "[?principalName=='$ADMIN_IDENTITY'].objectId")" ] \
  || fail "$ADMIN_IDENTITY is not an administrator yet: run infra/database.sh first"

object_id=$(administrators "[?principalName=='$removed'].objectId")
if [ -z "$object_id" ]; then
  echo "ok: $removed is not an administrator of the database; nothing to remove"
else
  az postgres flexible-server microsoft-entra-admin delete --resource-group "$RESOURCE_GROUP" --server-name "$server" \
    --object-id "$object_id" --yes --output none
  [ -z "$(administrators "[?principalName=='$removed'].objectId")" ] || fail "$removed is still an administrator"
  echo "ok: $removed is no longer an administrator of the database"
fi
echo "ok: administrators: $(administrators "[].principalName" | paste -sd ' ' -)"
