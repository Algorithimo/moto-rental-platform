#!/usr/bin/env bash
# What the migration job runs (issue #18), inside Azure, next to the database:
#   1. makes the role of the applications, when it does not exist;
#   2. applies the migrations (a script made when the image was built: each migration already applied is skipped);
#   3. gives the role of the applications what it needs to read and write rows.
# It signs in as the managed identity of the job, the administrator of the server: the password of the
# connection is a token of that identity, valid for minutes. With PGPASSWORD already set no token is asked,
# which is how the image is checked against a local PostgreSQL.
set -euo pipefail
cd "$(dirname "$0")"

: "${PGHOST:?the host of the server}" "${ADMIN_ROLE:?the role that signs in}" "${APP_ROLE:?the role of the applications}"
DATABASE="${DATABASE:-motorcycle_rental}"
SSL_MODE="${SSL_MODE:-verify-full}"

if [ -z "${PGPASSWORD:-}" ]; then
  : "${IDENTITY_ENDPOINT:?no managed identity here}" "${IDENTITY_HEADER:?no managed identity here}" "${AZURE_CLIENT_ID:?the client id of the identity}"
  answer=$(curl --silent --show-error --fail --max-time 30 --header "X-IDENTITY-HEADER: $IDENTITY_HEADER" \
    "$IDENTITY_ENDPOINT?api-version=2019-08-01&resource=https://ossrdbms-aad.database.windows.net&client_id=$AZURE_CLIENT_ID")
  PGPASSWORD=$(jq --raw-output '.access_token // empty' <<< "$answer")
  [ -n "$PGPASSWORD" ] || { echo "FAIL: the managed identity gave no token for the database" >&2; exit 1; }
  ASK_AZURE_FOR_THE_ROLE=1
fi
export PGPASSWORD
# The certificate of the server is checked against the authorities of the system.
if [ "$SSL_MODE" = "verify-full" ]; then export PGSSLROOTCERT=system; fi
export PGCONNECT_TIMEOUT=30
sql() { psql "host=$PGHOST dbname=$1 user=$ADMIN_ROLE sslmode=$SSL_MODE" --no-psqlrc --quiet --set ON_ERROR_STOP=1 "${@:2}"; }

# The role of the applications is made in the database "postgres", where the function of the server lives.
exists=$(sql postgres --tuples-only --no-align --set role="$APP_ROLE" <<< "select count(*) from pg_roles where rolname = :'role';")
if [ "$exists" = "0" ]; then
  [ -n "${ASK_AZURE_FOR_THE_ROLE:-}" ] || { echo "FAIL: the role $APP_ROLE does not exist; outside Azure create it first" >&2; exit 1; }
  sql postgres --set role="$APP_ROLE" <<< "select pgaadauth_create_principal(:'role', false, false);" > /dev/null
fi
echo "ok: role $APP_ROLE exists, with no administration"

applied() {   # how many migrations the database has; none when the table of the history does not exist yet
  has=$(sql "$DATABASE" --tuples-only --no-align <<< "select count(*) from pg_tables where schemaname = 'public' and tablename = '__EFMigrationsHistory';")
  if [ "$has" = "0" ]; then echo 0; else sql "$DATABASE" --tuples-only --no-align <<< 'select count(*) from "__EFMigrationsHistory";'; fi
}
before=$(applied)
sql "$DATABASE" --file migrations.sql > /dev/null
after=$(applied)
echo "ok: migrations applied: $before before, $after after"

sql "$DATABASE" --set app_role="$APP_ROLE" --set database="$DATABASE" --file database-roles.sql
echo "ok: $APP_ROLE reads and writes rows in $DATABASE"
