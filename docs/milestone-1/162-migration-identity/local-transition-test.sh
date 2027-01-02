#!/usr/bin/env bash
# Local proof of the change of the identity of the migrations (issue #162), against a throwaway PostgreSQL 16.
# It starts from what is published today, made by the run.sh and the database-roles.sql of main before the
# issue (commit BEFORE), and runs the real image of the migrator over it. Nothing here touches Azure or the
# Compose stack: its own containers, network and random passwords, no port on the host, all removed at the end.
# A role "azure_pg_admin" that owns the schema public stands in for the one of the service, and the two
# administrators are its members, with CREATEROLE and CREATEDB and without superuser.
#
#   bash docs/milestone-1/162-migration-identity/local-transition-test.sh
set -euo pipefail
cd "$(dirname "$0")/../../.."
export MSYS_NO_PATHCONV=1

BEFORE="${BEFORE:-3d7522f85e46da57fd89c6a34697fa86711c2dd3}"
name="moto-rental-162-$$"
server="$name-postgres"
image="$name-migrator"
database=motorcycle_rental
random() { od -An -N16 -tx1 /dev/urandom | tr -d ' \n'; }
super_password=$(random); old_password=$(random); new_password=$(random)
work="docs/milestone-1/162-migration-identity/.work-$$"
mkdir "$work"

cleanup() {
  docker rm --force "$server" > /dev/null 2>&1 || true
  docker network rm "$name" > /dev/null 2>&1 || true
  docker image rm --force "$image:now" "$image:before" "$image:next" > /dev/null 2>&1 || true
  rm -rf "$work"
}
trap cleanup EXIT

step() { printf '\n== %s ==\n' "$*"; }
ok() { echo "ok: $*"; }
fail() { echo "FAIL: $*" >&2; exit 1; }
sql() { docker exec -i "$server" psql --username "$1" --dbname "${DB:-$database}" --no-psqlrc --quiet --tuples-only --no-align --set ON_ERROR_STOP=1; }
equal() { [ "$2" = "$3" ] || fail "$1: expected '$3', got '$2'"; ok "$1: $2"; }
refused() {   # refused <what> <text of the error> <role>, the statement on the standard input
  local out
  if out=$(sql "$3" 2>&1); then fail "$1 was accepted"; fi
  grep --quiet -- "$2" <<< "$out" || fail "$1 failed for another reason: $out"
  echo "refused as expected: $1"; sed 's/^/    /' <<< "$out"
}
# The migrator as the job runs it: migrate <tag> <administrator> <its password> [more options of docker run].
migrate() {
  docker run --rm --network "$name" --env PGHOST="$server" --env SSL_MODE=disable --env DATABASE="${DB:-$database}" \
    --env APP_ROLE=the-app --env ADMIN_ROLE="$2" --env PGPASSWORD="$3" "${@:4}" "$image:$1" 2>&1 | sed 's/^/  job: /'
}
transition() { migrate "${1:-now}" new-admin "$new_password" --env PREVIOUS_ADMIN_ROLE=old-admin --env PREVIOUS_PGPASSWORD="$old_password"; }
rows() {   # a fingerprint of every row of every table
  sql postgres <<< "select format('select %L, count(*), md5(coalesce(string_agg(t::text, chr(10) order by t::text), '''')) from public.%I t', relname, relname)
    from pg_class where relnamespace = 'public'::regnamespace and relkind = 'r' order by relname \gexec"
}
everything() {   # roles, memberships, schema, privileges and rows; the random token pg_dump writes is left out
  docker exec "$server" pg_dumpall --username postgres --roles-only | grep -v '^\\\(un\)\?restrict'
  docker exec "$server" pg_dump --username postgres "$database" | grep -v '^\\\(un\)\?restrict'
}

step "Images: the migrator of this branch, and the one of main before the issue"
docker build --quiet --target migrator --tag "$image:now" MotorcycleRental > /dev/null
git show "$BEFORE:MotorcycleRental/migrator/run.sh" > "$work/run.sh"
git show "$BEFORE:MotorcycleRental/migrator/database-roles.sql" > "$work/database-roles.sql"
printf 'FROM %s\nCOPY run.sh database-roles.sql ./\n' "$image:now" > "$work/Dockerfile"
docker build --quiet --tag "$image:before" "$work" > /dev/null
# A migration of the future: it changes a table of the past, makes a new one and writes the history.
cat > "$work/next.sql" <<'SQL'

START TRANSACTION;
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '29990101000000_LocalTest') THEN
    ALTER TABLE "Motorcycles" ADD "LocalTest" integer;
    CREATE TABLE "LocalTest" ("Id" serial PRIMARY KEY, "Note" text);
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES ('29990101000000_LocalTest', '10.0.0');
    END IF;
END $EF$;
COMMIT;
SQL
printf 'FROM %s\nUSER 0\nCOPY next.sql /tmp/next.sql\nRUN cat /tmp/next.sql >> migrations.sql\nUSER 65532:65532\n' "$image:now" > "$work/Dockerfile"
docker build --quiet --tag "$image:next" "$work" > /dev/null
ok "built"

step "The published state of today, made by the migrator of main as old-admin"
docker network create "$name" > /dev/null
docker run --detach --name "$server" --network "$name" --env POSTGRES_PASSWORD="$super_password" postgres:16 > /dev/null
for _ in $(seq 1 60); do   # the first start of the image listens on the socket only, so ask over TCP
  if docker exec "$server" pg_isready --host 127.0.0.1 --username postgres > /dev/null 2>&1; then break; fi
  sleep 1
done
DB=postgres sql postgres <<SQL
create role azure_pg_admin nologin;
create role "old-admin" login createrole createdb password '$old_password' in role azure_pg_admin;
create role "new-admin" login createrole createdb password '$new_password' in role azure_pg_admin;
create database $database owner azure_pg_admin;
create database fresh_rental owner azure_pg_admin;
SQL
for db in postgres "$database" fresh_rental; do DB=$db sql postgres <<< 'alter schema public owner to azure_pg_admin;'; done
DB=postgres sql old-admin <<< 'create role "the-app" login;'
migrate before old-admin "$old_password"
sql the-app <<'SQL'
insert into "Motorcycles" ("Id", "Identifier", "Year", "Model", "Plate", "CreatedAt", "UpdatedAt")
  select gen_random_uuid(), 'moto-' || n, 2024, 'Model', 'ABC1D' || n, now(), now() from generate_series(10, 14) n;
SQL
equal "tables owned by old-admin" "$(sql postgres <<< "select count(*) from pg_tables where schemaname = 'public' and tableowner = 'old-admin'")" 9
rows_before=$(rows); sed 's/^/  /' <<< "$rows_before"

step "Seen failing first: what the transition is for"
refused "new-admin changes a table of old-admin" "must be owner" new-admin <<< 'alter table "Motorcycles" add "X" int;'
refused "old-admin is removed as it is today" "cannot be dropped" postgres <<< 'drop role "old-admin";'
if out=$(migrate now new-admin "$new_password"); then echo "$out"; fail "the migrator passed over tables of another owner"; fi
grep --quiet "PREVIOUS_ADMIN_ROLE" <<< "$out" || fail "the migrator does not say what to do: $out"
echo "refused as expected: the migrator as new-admin, without the previous administrator"; echo "$out"
refused "old-admin is removed after the reassign alone (rolled back)" "default privileges" postgres <<'SQL'
begin;
reassign owned by "old-admin" to migrations_owner;
drop role "old-admin";
SQL
equal "rows after the refusals" "$([ "$(rows)" = "$rows_before" ] && echo identical)" identical

step "The transition: the job with both identities"
transition
equal "tables not owned by migrations_owner" "$(sql postgres <<< "select count(*) from pg_tables where schemaname = 'public' and tableowner <> 'migrations_owner'")" 0
equal "tables owned by migrations_owner" "$(sql postgres <<< "select count(*) from pg_tables where schemaname = 'public' and tableowner = 'migrations_owner'")" 9
equal "rows" "$([ "$(rows)" = "$rows_before" ] && echo identical)" identical
equal "members of migrations_owner" "$(sql postgres <<< "select string_agg(distinct member::regrole::text, ',') from pg_auth_members where roleid = 'migrations_owner'::regrole")" '"new-admin"'
equal "migrations_owner signs in, administers" "$(sql postgres <<< "select rolcanlogin, rolsuper or rolcreaterole or rolcreatedb from pg_roles where rolname = 'migrations_owner'")" "f|f"

step "The transition again, and after an interruption: nothing changes"
everything > "$work/first"
transition
everything > "$work/second"
diff "$work/first" "$work/second" || fail "the second run changed something"
ok "roles, schema, privileges and rows identical after the second run"
sql new-admin <<< 'grant migrations_owner to "old-admin" with inherit true, set true;'   # what a job stopped half way leaves
transition > /dev/null
everything > "$work/second"
diff "$work/first" "$work/second" || fail "the grant left by an interruption is still there"
ok "a grant left by an interrupted transition is removed by the next run"

step "The report names what would still block the removal"
DB=postgres sql postgres <<< 'create schema leftover authorization "old-admin";'
DB=fresh_rental sql postgres <<< 'create schema leftover authorization "old-admin";'
sql postgres <<SQL
create schema leftover; grant usage on schema leftover to "old-admin";
grant create on database $database to "old-admin";
SQL
out=$(transition); grep -A4 "CHECK" <<< "$out" || fail "the report says nothing: $out"
for expected in "postgres: owns schema leftover" "fresh_rental: owns pg_namespace" "$database: is in the privileges of schema leftover" "shared by all databases: is in the privileges of database $database"; do
  grep --quiet "  $expected" <<< "$out" || fail "the report does not name '$expected'"
done
for db in postgres fresh_rental "$database"; do DB=$db sql postgres <<< 'drop schema leftover;'; done
sql postgres <<< "revoke create on database $database from \"old-admin\";"
everything > "$work/second"
diff "$work/first" "$work/second" || fail "the leftovers of the test were not cleaned"
ok "the four are named, in every database"

step "new-admin alone applies a migration that changes a table of the past"
migrate next new-admin "$new_password"
equal "owner of the new table" "$(sql postgres <<< "select tableowner from pg_tables where tablename = 'LocalTest'")" migrations_owner
equal "migrations in the history" "$(sql postgres <<< 'select count(*) from "__EFMigrationsHistory"')" 15

step "The applications still read and write, the new table included, and nothing else"
equal "rows of the applications" "$(sql the-app <<'SQL'
update "Motorcycles" set "LocalTest" = 1 where "Identifier" = 'moto-10';
insert into "LocalTest" ("Note") values ('one'), ('two');
update "LocalTest" set "Note" = 'three' where "Note" = 'two';
delete from "LocalTest" where "Note" = 'one';
select (select count(*) from "Motorcycles"), (select string_agg("Note", ',') from "LocalTest");
SQL
)" "5|three"
refused "the applications create a table" "permission denied" the-app <<< 'create table x (i int);'
refused "the applications change a table" "must be owner" the-app <<< 'alter table "Motorcycles" add "Y" int;'
refused "the applications write the history" "permission denied" the-app <<< 'delete from "__EFMigrationsHistory";'
refused "the applications work as the owner" "permission denied" the-app <<< 'set role migrations_owner;'

step "old-admin is removed, as the service does when it stops being an administrator"
sql postgres <<< 'drop role "old-admin";'
ok 'DROP ROLE "old-admin"'
transition next   # the setting of the transition left on by mistake
migrate next new-admin "$new_password"

step "An empty database: the first installation"
DB=fresh_rental migrate now new-admin "$new_password"
equal "tables of the empty database owned by migrations_owner" "$(DB=fresh_rental sql postgres <<< "select count(*) from pg_tables where schemaname = 'public' and tableowner = 'migrations_owner'")" 9

printf '\nPASS: the transition holds on a local PostgreSQL 16\n'
