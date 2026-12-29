#!/usr/bin/env bash
# Local proof that the migration of the outbox (issue #56) needs no new grant, against a throwaway PostgreSQL 16:
# the migrator of main makes the database as it is published, the migrator of this branch adds the table, and the
# role of the applications, which no script granted anything on that table by name, writes and reads it.
# Nothing here touches Azure or the Compose stack: its own containers, network and random passwords, no port on
# the host, all removed at the end.
#   bash docs/milestone-1/056-outbox/migration-check.sh
set -euo pipefail
cd "$(dirname "$0")/../../.."
export MSYS_NO_PATHCONV=1

BEFORE="${BEFORE:-0eae9cf}"
name="moto-rental-056-$$"
server="$name-postgres"
image="$name-migrator"
database=motorcycle_rental
random() { od -An -N16 -tx1 /dev/urandom | tr -d ' \n'; }
super_password=$(random); admin_password=$(random)
work="docs/milestone-1/056-outbox/.work-$$"
mkdir "$work"
cleanup() {
  docker rm --force "$server" > /dev/null 2>&1 || true
  docker network rm "$name" > /dev/null 2>&1 || true
  docker image rm --force "$image:now" "$image:before" > /dev/null 2>&1 || true
  rm -rf "$work"
}
trap cleanup EXIT
sql() { docker exec -i "$server" psql --username "$1" --dbname "${2:-$database}" --no-psqlrc --quiet --tuples-only --no-align --set ON_ERROR_STOP=1; }
migrate() {
  docker run --rm --network "$name" --env PGHOST="$server" --env SSL_MODE=disable --env DATABASE="$database" \
    --env APP_ROLE=the-app --env ADMIN_ROLE=the-admin --env PGPASSWORD="$admin_password" "$image:$1" 2>&1 | sed 's/^/  job: /'
}

echo "== Images: the migrator of main ($BEFORE) and the one of this branch"
git archive "$BEFORE" MotorcycleRental | tar -x -C "$work"
docker build --quiet --target migrator --tag "$image:before" "$work/MotorcycleRental" > /dev/null
docker build --quiet --target migrator --tag "$image:now" MotorcycleRental > /dev/null

docker network create "$name" > /dev/null
docker run --detach --name "$server" --network "$name" --env POSTGRES_PASSWORD="$super_password" postgres:16 > /dev/null
for _ in $(seq 1 60); do docker exec "$server" pg_isready --host 127.0.0.1 --username postgres > /dev/null 2>&1 && break; sleep 1; done
sql postgres postgres <<SQL
create role the_service nologin;
create role "the-admin" login createrole createdb password '$admin_password' in role the_service;
create database $database owner the_service;
SQL
sql postgres <<< 'alter schema public owner to the_service;'
sql the-admin postgres <<< 'create role "the-app" login;'

echo "== The database as it is published"
migrate before
echo "== The migrator of this branch"
migrate now
echo "== And again"
migrate now

echo "== The role of the applications on the new table"
sql the-app <<'SQL'
insert into "OutboxMessages" ("Id", "Type", "Payload", "OccurredAt", "Attempts", "CreatedAt", "UpdatedAt")
  select gen_random_uuid(), 'Test', '{}', now(), 0, now(), now() from generate_series(1, 3);
update "OutboxMessages" set "SentAt" = now() where "Position" = 1;
select 'rows, positions, waiting: ' || count(*) || ', ' || string_agg("Position"::text, ' ' order by "Position") || ', ' || count(*) filter (where "SentAt" is null) from "OutboxMessages";
select 'the lock of the dispatcher: ' || pg_try_advisory_xact_lock(5600056);
SQL
if out=$(sql the-app 2>&1 <<< 'alter table "OutboxMessages" add "X" int;'); then echo "FAIL: the applications changed the table"; exit 1; fi
echo "refused as expected, the applications change the table: $out"
echo "PASS"
