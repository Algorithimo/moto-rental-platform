#!/usr/bin/env bash
# The checks of #27 that need the stack, each one a function, run in the copy made by local-copy.sh.
# Usage: bash checks.sh <check> <folder of the copy>. No password and no signed token is printed.
set -uo pipefail
evidence=$(cd "$(dirname "$0")" && pwd)
cd "$2/MotorcycleRental"
api=http://127.0.0.1:28080; idp=http://127.0.0.1:28180/realms/moto-rental
value() { sed -n "s/^$1=//p" .env; }
run() { echo "\$ $*"; "$@"; echo "[exit $?]"; }
# up, with the time, the exit code and only the lines of Compose that say what went wrong
up() { local s=$SECONDS code=0; docker compose up -d --wait "$@" > ../up.log 2>&1 || code=$?; grep -iE "didn't complete|exited \(|is unhealthy|run .bash init-env|required variable" ../up.log | sort -u; echo "\$ docker compose up -d --wait $*  [exit $code, $((SECONDS-s)) s]"; }
# pgAdmin goes first with its volume, which has no name: "down" alone would leave it on the machine.
down() { docker compose rm -sfv pgadmin > /dev/null 2>&1; docker compose down "$@" > /dev/null 2>&1; echo "\$ docker compose down $*  [exit $?]"; }
sub() { local c; c=$(bash get-token.sh "$1" --claims) || return; echo "$c" | node -e 'const c=JSON.parse(require("fs").readFileSync(0));console.log(process.argv[1]+": sub "+c.sub+", roles "+JSON.stringify(c.roles))' "$1"; }
subs() { sub admin; sub driver; }
sql() { docker compose exec -T postgres psql -U postgres -tA "$@" | tr -d '\r'; }
motorcycle() { curl -s -o /dev/null -w "registering the motorcycle $1 answers %{http_code}\n" -H 'Content-Type: application/json' -d "{\"identifier\":\"$1\",\"year\":2023,\"model\":\"Check\",\"plate\":\"$2\"}" $api/api/admin/motorcycles; }
rows() { echo "stored: $(sql -d motorcycle_rental_dev -c 'select (select count(*) from "Motorcycles")||$$ motorcycles, $$||(select count(*) from "Drivers")||$$ drivers$$')"; }
driver() { curl -s -o /dev/null -w "registering a driver answers %{http_code}\n" -H 'Content-Type: application/json' -d '{"identifier":"check-driver","name":"Check Driver","cnpj":"12345678000195","birthDate":"1990-05-15","cnhNumber":"12345678901","cnhType":"A"}' $api/api/drivers; }
keycloak_log() { docker compose logs --no-log-prefix keycloak 2>&1 | grep -E "$1" | cut -c1-300 | head -n "${2:-3}"; }
wait_api() { for _ in $(seq 60); do [ "$(curl -s -o /dev/null -w '%{http_code}' $api/health/ready)" = 200 ] && return; sleep 1; done; echo "API not ready"; }

v2() {
  for p in admin driver; do echo "\$ bash get-token.sh $p --claims"; bash get-token.sh $p --claims | node -e 'const c=JSON.parse(require("fs").readFileSync(0));console.log(JSON.stringify(c,null,2)+"\nexp less iat: "+(c.exp-c.iat))'; done
}
v3() {
  git init -q . 2>/dev/null; git status --porcelain --ignored > ../files.before
  a=$(bash get-token.sh admin); b=$(bash get-token.sh admin); [ "$a" != "$b" ] && echo "two runs give two different tokens"
  bash get-token.sh admin > ../out 2> ../err; echo "standard output: $(wc -l < ../out) line, with the password in it: $(grep -c "$(value TEST_ADMIN_PASSWORD)" ../out); error output: $(wc -c < ../err) bytes"
  docker compose pause keycloak >/dev/null 2>&1; s=$SECONDS
  bash get-token.sh admin > ../out 2> ../err & sleep 4
  powershell.exe -NoProfile -Command 'Get-CimInstance Win32_Process | % CommandLine' > ../processes
  echo "while it waits: $(grep -c 'grant_type=password' ../processes) command lines of curl seen, $(grep -c "$(value TEST_ADMIN_PASSWORD)" ../processes) of all $(wc -l < ../processes) with the password"
  wait $!; echo "a Keycloak that accepts and never answers: exit $?, $((SECONDS-s)) s; output $(wc -c < ../out) bytes; error: $(cat ../err)"
  docker compose unpause keycloak >/dev/null 2>&1
  git status --porcelain --ignored | diff ../files.before - && echo "no new file"; rm -rf .git ../out ../err ../processes
}
v5() {
  run bash check-realm.sh
  echo "the four values of .env that concern Keycloak, searched in the realm file: $(for n in KEYCLOAK_ADMIN_PASSWORD KEYCLOAK_DB_PASSWORD TEST_ADMIN_PASSWORD TEST_DRIVER_PASSWORD; do grep -c "$(value $n)" keycloak/import/moto-rental-realm.json; done | tr '\n' ' ')"
  f=keycloak/import/moto-rental-realm.json; cp $f ../realm.json
  wrong() { echo "-- $1"; node -e 'const fs=require("fs"),f=process.argv[1],r=JSON.parse(fs.readFileSync(f));eval(process.argv[2]);fs.writeFileSync(f,JSON.stringify(r,null,2))' $f "$2"; bash check-realm.sh; echo "[exit $?]"; cp ../realm.json $f; }
  wrong 'a password written' 'r.users[0].credentials[0].value="abc"'
  wrong 'a password with a default' 'r.users[0].credentials[0].value="${TEST_ADMIN_PASSWORD:abc}"'
  wrong 'two names' 'r.users[0].credentials[0].value="${TEST_ADMIN_PASSWORD,B}"'
  wrong 'a client with a secret' 'r.clients[0].secret="abc"'
  wrong 'a variable the container does not receive' 'r.users[1].credentials[0].value="${TEST_DRIVR_PASSWORD}"'
  wrong 'a role typed wrong' 'r.users[1].realmRoles=["drivr"]'
  wrong 'admin for who signs up' 'r.roles.realm[2].composites.realm.push("admin")'
  wrong 'the composites inside defaultRole' 'r.defaultRole.composites=r.roles.realm.pop().composites'
  wrong 'fullScopeAllowed left out' 'delete r.clients[0].fullScopeAllowed'
  wrong 'the password grant in the client of the browser' 'r.clients[0].directAccessGrantsEnabled=true'
  wrong 'frontendUrl' 'r.attributes={frontendUrl:"http://localhost:1"}'
  run bash check-realm.sh
}
v14() {
  run bash check-ports.sh
  address=$(powershell.exe -NoProfile -Command '(Get-NetIPAddress -AddressFamily IPv4 | ? { $_.IPAddress -notmatch "^(127|169\.254)\." } | select -First 1).IPAddress' | tr -d '\r')
  curl -s -o /dev/null --max-time 5 "$idp"; echo "Keycloak at 127.0.0.1: curl exit $?"
  curl -s -o /dev/null --max-time 5 "http://$address:28180/realms/moto-rental"; echo "Keycloak at the network address of the machine: curl exit $? (7: refused, 28: no answer)"
}
v15() {
  show() { node -e 'const s=JSON.parse(require("fs").readFileSync(0));console.log(process.argv[1]+"\n  issuer "+s.issuer+"\n  jwks_uri "+s.jwks_uri+"\n  authorization_endpoint "+s.authorization_endpoint)' "$1"; }
  curl -s http://localhost:28180/realms/moto-rental/.well-known/openid-configuration | show localhost
  curl -s $idp/.well-known/openid-configuration | show 127.0.0.1
  docker compose exec -T postgres wget -qO- http://keycloak:8080/realms/moto-rental/.well-known/openid-configuration | show 'inside the network'
  echo "keys read inside the network: $(docker compose exec -T postgres wget -qO- http://keycloak:8080/realms/moto-rental/protocol/openid-connect/certs | grep -o '"kid"' | wc -l)"
}
console_signs_in() { value KEYCLOAK_ADMIN_PASSWORD | tr -d '\n' | curl -s -o /dev/null -w 'the administrator of the console signs in: %{http_code}\n' -d grant_type=password -d client_id=admin-cli -d username=admin --data-urlencode password@- http://127.0.0.1:28180/realms/master/protocol/openid-connect/token; }
whole() { subs; console_signs_in; node "$evidence/sign-up.mjs"; }
v4() { up; docker compose ps -a --format '{{.Name}} {{.Status}}' | grep keycloak; docker logs --tail 3 i27_keycloak_db; }
v6_before() { # in a copy of main
  bash init-env.sh; sort .env > ../env.before; up; wait_api; motorcycle v6-1 VSX1A23; driver; rows
  docker inspect -f '{{.Id}}' i27_db > ../ids
}
v6_after() { # the same folder, changed to the branch
  echo "-- no init-env.sh yet"; up; docker compose ps 2>&1 | grep -o 'required variable.*'; echo "still running: $(docker ps --format '{{.Names}}' | grep -c '^i27')"
  echo "-- init-env.sh"; bash init-env.sh; echo "old lines that changed: $(sort .env | comm -13 - ../env.before | wc -l); lines added: $(sort .env | comm -23 - ../env.before | wc -l)"
  echo "-- up again"; up --build; wait_api
  docker inspect -f '{{.Id}}' i27_db | diff ../ids - && echo "the same container of the database"
  rows; curl -s "$api/api/admin/motorcycles?plate=VSX1A23" | grep -o '"plate":"VSX1A23"'; subs
}
v8() {
  wait_api; driver; rows; subs
  echo "-- up again"; up; subs; rows
  echo "-- down and up"; down; up; wait_api; subs; rows
  echo "-- down --volumes, twice, and up"; down --volumes; down --volumes; up; wait_api; subs; rows
  echo "-- from nothing, keycloak-db stopped after the role and before the database"; down --volumes
  cp keycloak/database.sql ../database.sql; { sed '/^-- template0/,$d' ../database.sql; echo 'select 1/0;'; } > keycloak/database.sql
  up; echo "role $(sql -c "select count(*) from pg_roles where rolname='keycloak'"), database $(sql -c "select count(*) from pg_database where datname='keycloak'")"
  cp ../database.sql keycloak/database.sql; up; whole
}
v9() {
  f=keycloak/import/moto-rental-realm.json; cp $f ../realm.json
  echo "-- a role that Keycloak creates by itself in the default role, from nothing"; down --volumes
  sed -i 's/"composites": { "realm": \[ "driver" \] }/"composites": { "realm": [ "driver", "uma_authorization" ] }/' $f
  up; keycloak_log 'composite realm role'; docker inspect -f 'the container ended with {{.State.ExitCode}}' i27_keycloak
  echo "realms stored: $(sql -d keycloak -c 'select count(*) from realm')"
  cp ../realm.json $f; echo "-- corrected"; up; whole
  for line in 'Initializing database schema' 'Full model import requested'; do
    echo "-- from nothing, killed at the line \"$line\""; down --volumes
    docker compose up -d --wait > ../up.log 2>&1 & 
    until docker logs i27_keycloak 2>&1 | grep -q "$line"; do sleep 0.2; done
    docker kill i27_keycloak >/dev/null; code=0; wait $! || code=$?
    echo "that up: exit $code; $(grep -E 'exited \(' ../up.log | tail -1)"
    echo "stored: $(sql -d keycloak -c "select count(*) from pg_tables where schemaname='public'") tables, $(sql -d keycloak -c 'select count(*) from realm' 2>/dev/null || true) realms"
    up; whole
  done
}
v10() {
  f=keycloak/import/moto-rental-realm; down --volumes; mv $f.json $f.txt
  up; echo "realms stored: $(sql -d keycloak -c 'select name from realm' | tr '\n' ' ')"
  mv $f.txt $f.json; echo "-- corrected, and the container that runs is left alone"; up; echo "-- docker compose restart keycloak"; docker compose restart keycloak >/dev/null 2>&1; up; whole
}
v11() {
  subs; echo "-- the volume has another password than .env, with Keycloak running"
  sql -c "alter user postgres password 'other'" ; up; docker logs --tail 2 i27_keycloak_db 2>&1; subs
  echo "-- corrected"; sql -c "alter user postgres password '$(value POSTGRES_PASSWORD)'"; up; subs
  echo "-- the same on a stack with no Keycloak"; docker compose rm -sf keycloak keycloak-db >/dev/null 2>&1; sql -c "alter user postgres password 'other'"; up keycloak; docker logs --tail 2 i27_keycloak_db 2>&1
  sql -c "alter user postgres password '$(value POSTGRES_PASSWORD)'"; up; subs
  echo "-- from nothing, the creation of the database held by a lock"; down --volumes; up postgres
  sql -c 'begin; lock table pg_database in exclusive mode; select pg_sleep(120)' >/dev/null 2>&1 & sleep 2
  up keycloak; docker logs --tail 3 i27_keycloak_db 2>&1; docker logs i27_db 2>&1 | grep -c "$(value KEYCLOAK_DB_PASSWORD)" | sed 's/^/lines of the log of the database with the password: /'
  sql -c "select pg_terminate_backend(pid) from pg_stat_activity where query like '%pg_sleep(120)%' and pid <> pg_backend_pid()" >/dev/null; wait
  echo "-- the lock ended"; up; whole
}
v12() {
  wait_api; subs
  echo "-- 100 tokens asked together"
  value TEST_DRIVER_PASSWORD | tr -d '\n' | node -e '
    const p = require("fs").readFileSync(0, "utf8"), url = process.argv[1] + "/protocol/openid-connect/token";
    const ask = () => fetch(url, { method: "POST", body: new URLSearchParams({ grant_type: "password", client_id: "moto-rental-cli", username: "driver@example.test", password: p }) });
    Promise.all(Array.from({ length: 100 }, ask)).then(a => console.log("answers 200: " + a.filter(r => r.ok).length));' $idp &
  most=0; while kill -0 $! 2>/dev/null; do n=$(sql -c "select count(*) from pg_stat_activity where usename='keycloak'"); [ "$n" -le $most ] || most=$n; done
  echo "connections of Keycloak seen, at most: $most"; motorcycle v12-0 VTX0A23
  echo "-- the database stops"; docker compose stop postgres >/dev/null 2>&1; run bash get-token.sh admin; docker compose start postgres >/dev/null 2>&1
  for i in $(seq 30); do bash get-token.sh admin >/dev/null 2>&1 && break; sleep 1; done; echo "the database is back: a token after $i tries"; subs
  echo "-- Keycloak is stopped"; docker compose stop keycloak >/dev/null 2>&1; run bash get-token.sh admin; wait_api; motorcycle v12-1 VTX1A23; docker compose start keycloak >/dev/null 2>&1; up; subs
  echo "-- Keycloak accepts and never answers"; docker compose pause keycloak >/dev/null 2>&1; s=$SECONDS; run bash get-token.sh admin; echo "$((SECONDS-s)) s"; docker compose unpause keycloak >/dev/null 2>&1
  echo "-- other passwords in .env, the volume stays"; cp .env ../env; sed -i -E 's/^((TEST_DRIVER|KEYCLOAK_ADMIN)_PASSWORD)=.*/\1=other0other/' .env; up; run bash get-token.sh driver; console_signs_in; cp ../env .env; up; subs
  echo "-- wrong arguments"; run bash get-token.sh; run bash get-token.sh somebody
}
v13() {
  f=keycloak/import/moto-rental-realm.json; cp $f ../realm.json; cp docker-compose.yml ../compose.yml; down --volumes
  smoke() { local s=$SECONDS; bash smoke-test.sh > ../smoke.log 2>&1; echo "[exit $?, $((SECONDS-s)) s]"; grep -E '^(ok|FAIL|SMOKE|in the token|issuer)' ../smoke.log; }
  smoke; echo "-- the role of the driver is admin"; node -e 'const fs=require("fs"),f=process.argv[1],r=JSON.parse(fs.readFileSync(f));r.users[1].realmRoles=["admin"];fs.writeFileSync(f,JSON.stringify(r,null,2))' $f; smoke; cp ../realm.json $f
  echo "-- another KC_HOSTNAME"; sed -i 's#KC_HOSTNAME: .*#KC_HOSTNAME: http://localhost:28181#' docker-compose.yml; smoke; cp ../compose.yml docker-compose.yml
  echo "left of i27: $(docker ps -a --format '{{.Names}}' | grep -c '^i27') containers, $(docker volume ls -q | grep -c '^i27') volumes"
}
"$1"
