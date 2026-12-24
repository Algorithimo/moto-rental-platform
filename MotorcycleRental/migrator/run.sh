#!/usr/bin/env bash
# What the migration job runs (issues #18 and #162), inside Azure, next to the database:
#   1. makes the role of the applications and the role that owns the tables, when they do not exist;
#   2. once, when the administrator changes: hands over what the previous administrator owns;
#   3. applies the migrations (a script made when the image was built: each migration already applied is skipped);
#   4. gives the role of the applications what it needs to read and write rows.
# It signs in as the managed identity of the job, an administrator of the server: the password of the
# connection is a token of that identity, valid for minutes. The tables do not belong to that identity: they
# belong to migrations_owner, a role that cannot sign in and that the administrator works as.
# Step 2 runs only with PREVIOUS_ADMIN_ROLE. It signs in as that administrator too, because only the owner of
# a table gives it away. It deletes nothing and is safe to run again, also after an interruption.
# With PGPASSWORD (and PREVIOUS_PGPASSWORD) already set no token is asked, which is how the image is checked
# against a local PostgreSQL.
set -euo pipefail
cd "$(dirname "$0")"

: "${PGHOST:?the host of the server}" "${ADMIN_ROLE:?the role that signs in}" "${APP_ROLE:?the role of the applications}"
DATABASE="${DATABASE:-motorcycle_rental}"
SSL_MODE="${SSL_MODE:-verify-full}"
PREVIOUS_ADMIN_ROLE="${PREVIOUS_ADMIN_ROLE:-}"
OWNER_ROLE=migrations_owner

token_of() {   # token_of <client id of a managed identity of the job>
  local answer token
  : "${IDENTITY_ENDPOINT:?no managed identity here}" "${IDENTITY_HEADER:?no managed identity here}"
  answer=$(curl --silent --show-error --fail --max-time 30 --header "X-IDENTITY-HEADER: $IDENTITY_HEADER" \
    "$IDENTITY_ENDPOINT?api-version=2019-08-01&resource=https://ossrdbms-aad.database.windows.net&client_id=$1")
  token=$(jq --raw-output '.access_token // empty' <<< "$answer")
  [ -n "$token" ] || { echo "FAIL: the managed identity gave no token for the database" >&2; return 1; }
  echo "$token"
}
if [ -z "${PGPASSWORD:-}" ]; then
  PGPASSWORD=$(token_of "${AZURE_CLIENT_ID:?the client id of the identity}")
  ASK_AZURE_FOR_THE_ROLE=1
fi
export PGPASSWORD
# The certificate of the server is checked against the authorities of the system.
if [ "$SSL_MODE" = "verify-full" ]; then export PGSSLROOTCERT=system; fi
export PGCONNECT_TIMEOUT=30
sql_as() { psql "host=$PGHOST dbname=$2 user=$1 sslmode=$SSL_MODE" --no-psqlrc --quiet --set ON_ERROR_STOP=1 \
  --set app="$APP_ROLE" --set owner="$OWNER_ROLE" --set previous="$PREVIOUS_ADMIN_ROLE" "${@:3}"; }
sql() { sql_as "$ADMIN_ROLE" "$@"; }
value() { sql "$1" --tuples-only --no-align; }

# The role of the applications is made in the database "postgres", where the function of the server lives.
exists=$(value postgres <<< "select count(*) from pg_roles where rolname = :'app';")
if [ "$exists" = "0" ]; then
  [ -n "${ASK_AZURE_FOR_THE_ROLE:-}" ] || { echo "FAIL: the role $APP_ROLE does not exist; outside Azure create it first" >&2; exit 1; }
  sql postgres <<< "select pgaadauth_create_principal(:'app', false, false);" > /dev/null
fi
echo "ok: role $APP_ROLE exists, with no administration"

# The owner of the tables. Who creates a role may grant it but does not work as it, so it is granted here.
sql "$DATABASE" <<'SQL'
select format('create role %I nologin', :'owner')
  where not exists (select from pg_roles where rolname = :'owner') \gexec
select format('grant %I to %I with inherit true, set true', :'owner', current_user)
  where not (pg_has_role(:'owner', 'USAGE') and pg_has_role(:'owner', 'SET')) \gexec
grant usage, create on schema public to :"owner";
SQL
[ "$(value "$DATABASE" <<< "select has_schema_privilege(:'owner', 'public', 'CREATE');")" = "t" ] \
  || { echo "FAIL: $OWNER_ROLE cannot create tables in the schema public" >&2; exit 1; }
echo "ok: role $OWNER_ROLE exists, cannot sign in, and $ADMIN_ROLE works as it"

previous_depends() {   # what the previous administrator owns or granted in the database of the application
  value "$DATABASE" <<< "select count(*) from pg_shdepend where refclassid = 'pg_authid'::regclass
    and refobjid = (select oid from pg_roles where rolname = :'previous')
    and dbid = (select oid from pg_database where datname = current_database());"
}
report_previous() {   # report_previous <database> <false | true: also the shared objects and the other databases>
  sql "$1" --tuples-only --no-align --set rest="$2" <<'SQL'
select coalesce(b.datname, 'shared by all databases') || ': '
    || case d.deptype when 'o' then 'owns ' when 'a' then 'is in the privileges of ' else 'dependency "' || d.deptype::text || '" of ' end
    || coalesce(case when d.dbid = 0 or b.datname = current_database() then pg_describe_object(d.classid, d.objid, d.objsubid) end,
                d.classid::regclass || ' ' || d.objid)
  from pg_shdepend d
  join pg_roles r on r.oid = d.refobjid and d.refclassid = 'pg_authid'::regclass
  left join pg_database b on b.oid = d.dbid
  where r.rolname = :'previous'
    and (b.datname = current_database() or (:'rest'::boolean and (d.dbid = 0 or b.datname <> 'postgres')))
  order by 1;
SQL
}

if [ -n "$PREVIOUS_ADMIN_ROLE" ]; then
  [ "$PREVIOUS_ADMIN_ROLE" != "$ADMIN_ROLE" ] || { echo "FAIL: PREVIOUS_ADMIN_ROLE is the role that signs in" >&2; exit 1; }
  if [ "$(value "$DATABASE" <<< "select count(*) from pg_roles where rolname = :'previous';")" = "0" ]; then
    echo "ok: the previous administrator $PREVIOUS_ADMIN_ROLE does not exist; nothing to hand over"
  else
    if [ "$(previous_depends)" != "0" ]; then
      sql "$DATABASE" <<< 'grant :"owner" to :"previous" with inherit true, set true;'
      if [ -z "${PREVIOUS_PGPASSWORD:-}" ]; then
        PREVIOUS_PGPASSWORD=$(token_of "${PREVIOUS_AZURE_CLIENT_ID:?the client id of the previous identity}")
      fi
      # One transaction. The privileges of the applications on each table stay, so the API never loses access.
      # The default privileges are taken back by name, as database-roles.sql gave them before #162: DROP OWNED
      # would do it too, but would also drop anything the previous administrator still owned.
      PGPASSWORD="$PREVIOUS_PGPASSWORD" sql_as "$PREVIOUS_ADMIN_ROLE" "$DATABASE" --single-transaction <<'SQL'
reassign owned by :"previous" to :"owner";
alter default privileges in schema public revoke all on tables from :"app";
alter default privileges in schema public revoke all on sequences from :"app";
SQL
      echo "ok: what $PREVIOUS_ADMIN_ROLE owned in $DATABASE belongs to $OWNER_ROLE"
    else
      echo "ok: $PREVIOUS_ADMIN_ROLE owns nothing in $DATABASE; nothing to hand over"
    fi
    sql "$DATABASE" <<'SQL'
select format('revoke %I from %I', :'owner', :'previous')
  where exists (select from pg_auth_members where roleid = :'owner'::regrole and member = to_regrole(quote_ident(:'previous'))) \gexec
SQL
    left=$(report_previous "$DATABASE" true && report_previous postgres false)
    if [ -z "$left" ]; then
      echo "ok: $PREVIOUS_ADMIN_ROLE owns nothing and has no privilege in any database: it can be removed"
    else
      echo "CHECK: $PREVIOUS_ADMIN_ROLE still has what follows; its removal can be refused because of it"
      sed 's/^/  /' <<< "$left"
    fi
  fi
fi

others=$(value "$DATABASE" <<< "select string_agg(tablename || ' of ' || tableowner, ', ' order by tablename) from pg_tables where schemaname = 'public' and tableowner <> :'owner';")
if [ -n "$others" ]; then
  echo "FAIL: tables that do not belong to $OWNER_ROLE: $others. If they belong to a previous administrator, run once with PREVIOUS_ADMIN_ROLE" >&2
  exit 1
fi

applied() {   # how many migrations the database has; none when the table of the history does not exist yet
  has=$(value "$DATABASE" <<< "select count(*) from pg_tables where schemaname = 'public' and tablename = '__EFMigrationsHistory';")
  if [ "$has" = "0" ]; then echo 0; else value "$DATABASE" <<< 'select count(*) from "__EFMigrationsHistory";'; fi
}
before=$(applied)
sql "$DATABASE" --command "set role $OWNER_ROLE" --file migrations.sql > /dev/null
after=$(applied)
echo "ok: migrations applied: $before before, $after after"

sql "$DATABASE" --set database="$DATABASE" --file database-roles.sql
echo "ok: $APP_ROLE reads and writes rows in $DATABASE"
