#!/usr/bin/env bash
# Applies the migrations to the database of the published environment (issue #18) and gives the applications
# their role. The pipeline runs it before a deploy, signed in as its own identity, which is the administrator
# of the server; the password of each connection is a token of that sign-in, valid for minutes.
# Safe to run again: a migration already applied is skipped.
#
#   bash infra/migrate-database.sh
set -euo pipefail
cd "$(dirname "$0")"
. ./common.sh

ADMIN_ROLE="${ADMIN_ROLE:-id-moto-rental-deploy}"   # the name of the identity that is signed in
APP_ROLE="${APP_ROLE:-id-moto-rental-app}"          # the identity of the applications
DATABASE="${DATABASE:-motorcycle_rental}"

host=$(az postgres flexible-server list --resource-group "$RESOURCE_GROUP" --query "[0].fullyQualifiedDomainName" --output tsv | tr -d '\r')
[ -n "$host" ] || fail "no PostgreSQL server in $RESOURCE_GROUP: run infra/database.sh"

token=$(az account get-access-token --resource-type oss-rdbms --query accessToken --output tsv | tr -d '\r')
[ -n "$token" ] || fail "could not get a token for the database"
if [ -n "${GITHUB_ACTIONS:-}" ]; then echo "::add-mask::$token"; fi
export PGPASSWORD="$token"
sql() { psql "host=$host dbname=$1 user=$ADMIN_ROLE sslmode=require" --no-psqlrc --quiet --set ON_ERROR_STOP=1 "${@:2}"; }

# The role of the applications is made in the database "postgres", where the function of the server lives.
exists=$(sql postgres --tuples-only --no-align --set role="$APP_ROLE" <<< "select count(*) from pg_roles where rolname = :'role';")
if [ "$exists" = "0" ]; then
  sql postgres --set role="$APP_ROLE" <<< "select pgaadauth_create_principal(:'role', false, false);" > /dev/null
fi
echo "ok: role $APP_ROLE exists, with no administration"

before=$(sql "$DATABASE" --tuples-only --no-align <<< "select case when to_regclass('public.\"__EFMigrationsHistory\"') is null then 0 else (select count(*) from \"__EFMigrationsHistory\") end;" 2> /dev/null || echo 0)
( cd .. && dotnet tool restore > /dev/null \
  && ConnectionStrings__DefaultConnection="Host=$host;Database=$DATABASE;Username=$ADMIN_ROLE;Password=$token;SSL Mode=Require" \
     dotnet ef database update \
       --project MotorcycleRental/src/MotorcycleRental.Infrastructure \
       --startup-project MotorcycleRental/src/MotorcycleRental.Api > /dev/null )
after=$(sql "$DATABASE" --tuples-only --no-align <<< 'select count(*) from "__EFMigrationsHistory";')
echo "ok: migrations applied: $before before, $after after"

sql "$DATABASE" --set app_role="$APP_ROLE" --set database="$DATABASE" --file database-roles.sql
echo "ok: $APP_ROLE reads and writes rows in $DATABASE"
