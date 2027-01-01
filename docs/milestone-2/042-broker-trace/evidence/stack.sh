#!/usr/bin/env bash
# The proof of #42 on Compose, in a copy of the stack that shares nothing with another one: project i42, names i42_*,
# every published port moved, its own ".env", its own volumes. Run from the repository root, in this order:
#   folder=$(bash <this file> up [commit])   starts the copy with that commit (HEAD); prints its folder
#   bash <this file> prove <folder>          C1 and C2: a motorcycle of 2024, its trace and its lines in both logs
#   bash <this file> outage <folder>         C3: the same with the broker stopped for two attempts, and back
#   bash <this file> smoke <folder>          C4: the smoke test, first with two things broken on purpose, to see it fail
#   bash <this file> remove <folder>         removes all of i42 and compares what belongs to others with before
# No secret and no token is printed. The port of the dashboard is 38888, and its token is in the .env of the copy.
set -euo pipefail
die() { echo "FAIL: $1" >&2; exit 1; }
ok() { echo "ok: $1"; }
others() { { docker ps -a --format 'container {{.Names}} {{.State}}'; docker volume ls --format 'volume {{.Name}}'; docker network ls --format 'network {{.Name}}'; } | grep -vE ' (i42|testcontainers)' | sort; }
url=http://127.0.0.1:38080

as() { # <person> <method> <path> [body] [curl options]: the body, the identifier of the answer and its status in the last lines
  local person=$1 method=$2 path=$3 body=${4:-}; shift $(($# > 4 ? 4 : $#))
  printf 'Authorization: Bearer %s' "$(bash get-token.sh "$person")" | curl --silent --write-out '\n%header{x-request-id}\n%{http_code}' --header @- \
    --request "$method" ${body:+--header 'Content-Type: application/json' --data "$body"} "$@" "$url$path"
}
status() { printf '%s' "$1" | tail -n 1; }
request() { printf '%s' "$1" | tail -n 2 | head -n 1; }
data() { node -e 'const b = JSON.parse(process.argv[1].split("\n").slice(0, -2).join("\n")); console.log(b.data[process.argv[2]])' "$1" "$2"; }
sql() { docker compose exec -T postgres psql -U postgres -d motorcycle_rental_dev -t -A -c "$1" | tr -d '\r'; }
logs_of() { docker compose logs --no-log-prefix "$1" 2>&1 | grep -F "$2" | tr -d '\r'; }
register() { # <plate>: registers a motorcycle of the cutoff year; its trace is in the file "trace"
  answer=$(as admin POST /api/admin/motorcycles "{\"identifier\":\"$1\",\"year\":2024,\"model\":\"Proof\",\"plate\":\"$1\"}")
  [ "$(status "$answer")" = 201 ] || die "the motorcycle answered $answer"
  request "$answer" > trace; data "$answer" id > motorcycle
}
notified() { # <seconds>: waits for the notification
  for _ in $(seq 1 "$1"); do
    [ "$(sql "select count(*) from \"MotorcycleEvents\" where \"MotorcycleId\" = '$(cat motorcycle)'")" = 1 ] && { sleep 6; return; } # a batch of spans leaves every 5 s
    sleep 1
  done
  die "no notification, or more than one"
}

command=${1:-}; [ "$command" = up ] || { folder=${2:?the folder that "up" printed}; cd "$folder/MotorcycleRental"; }
case "$command" in
  up)
    for port in 35432 35050 35672 35673 30000 34200 38080 38180 38090 38091 38888; do
      ! (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null || die "the port $port is taken"
    done
    [ -z "$(docker ps -aq --filter label=com.docker.compose.project=i42)$(docker volume ls -q | grep '^i42_' || true)" ] || die "something of i42 exists"
    folder=$(mktemp -d); others > "$folder/before"
    git archive "${2:-HEAD}" MotorcycleRental web | tar -x -C "$folder"
    cd "$folder/MotorcycleRental"
    sed -i -E -e '1i name: i42' -e 's/container_name: motorcycle_rental_/container_name: i42_/' -e 's/image: motorcycle-rental-/image: i42-/' \
      -e 's/"127\.0\.0\.1:(5432|5050|5672):/"127.0.0.1:3\1:/; s/"127\.0\.0\.1:15672:/"127.0.0.1:35673:/; s/"127\.0\.0\.1:10000:/"127.0.0.1:30000:/; s/"127\.0\.0\.1:18888:/"127.0.0.1:38888:/' \
      -e 's/"127\.0\.0\.1:(4200|8080|8180|8090|8091):/"127.0.0.1:3\1:/' docker-compose.yml
    sed -i -E -e 's/localhost:(4200|8080|8180|8090|8091)/localhost:3\1/g' -e 's/127\.0\.0\.1:(4200|8180)/127.0.0.1:3\1/g' \
      -e 's/-p motorcycle-rental-smoke/-p i42/' docker-compose.yml smoke-test.sh get-token.sh keycloak/import/moto-rental-realm.json
    ! grep -nE '"127\.0\.0\.1:(5432|5050|5672|15672|10000|18888|4200|8080|8180|8090|8091):|container_name: motorcycle|image: motorcycle' docker-compose.yml >&2 || die "the copy still has a name or a port of the real stack"
    bash init-env.sh >&2
    docker compose up -d --build --wait api worker keycloak telemetry >/dev/null 2>&1 || die "the stack did not start"
    echo "$folder" ;;
  prove)
    register PRF4A42; notified 30; id=$(cat trace)
    echo "C1 (criterion 1): the registration answered 201 with X-Request-ID $id; one notification is stored"
    echo "the trace, for the browser: /traces/detail/$id"
    echo; echo "C2: the lines with that identifier, in the log of the API"; logs_of api "$id"
    echo "and in the log of the worker"; logs_of worker "$id"
    logs_of worker "$id" | grep -q 'Motorcycle created event .* handled' || die "the log of the worker has not the line of the event"
    ok "lines in both" ;;
  outage)
    docker compose stop rabbitmq >/dev/null 2>&1
    register PRF5A42; ok "with the broker stopped the registration answered 201: $(cat trace)"
    attempts() { sql "select \"Attempts\" from \"OutboxMessages\" where \"TraceParent\" like '00-$(cat trace)-%'"; }
    for _ in $(seq 1 120); do [ "$(attempts)" -ge 2 ] && break; sleep 1; done
    [ "$(attempts)" -ge 2 ] || die "two attempts were not made"; ok "$(attempts) attempts failed, and $(sql 'select count(*) from "MotorcycleEvents"') notification is stored, the one of before"
    docker compose start rabbitmq >/dev/null 2>&1
    notified 180; ok "with the broker back: one notification, after $(attempts) attempts"
    docker compose ps --format '{{.Service}} {{.State}}' | grep worker
    echo "C3: the trace, for the browser: /traces/detail/$(cat trace)" ;;
  smoke)
    docker compose down --volumes >/dev/null 2>&1
    red() { # <what> <file> <sed>
      cp "$2" whole.tmp; sed -i "$3" "$2"; ! cmp -s "$2" whole.tmp || die "nothing was broken: $1"
      if bash smoke-test.sh > smoke-red.log 2>&1; then die "the smoke test passed: $1"; fi
      echo "$1:"; grep -E '^FAIL' smoke-red.log || { tail -n 30 smoke-red.log; die "it failed for another reason"; }
      mv whole.tmp "$2"
    }
    red "with the log of the worker as it was before" src/MotorcycleRental.Worker/appsettings.json 's/"IncludeScopes": true/"IncludeScopes": false/'
    red "with the header not written in the message" src/MotorcycleRental.Infrastructure/Messaging/ConfirmedPublication.cs 's/if (EventTrace.Current is { } trace)/if (EventTrace.Current is { Length: 0 } trace)/'
    echo; bash smoke-test.sh 2>&1 | grep -E '^(ok|FAIL|SMOKE)' ;;
  remove)
    docker compose --profile client-agent down --volumes --remove-orphans >/dev/null 2>&1 || true
    docker rmi i42-api i42-worker i42-payment-simulator i42-web >/dev/null 2>&1 || true
    [ -z "$(docker ps -a --format '{{.Names}}' | grep '^i42')$(docker volume ls -q | grep '^i42')" ] || die "something of i42 is left"
    others | diff "$folder/before" - || die "the containers, volumes or networks of others are not the same"
    ok "nothing of i42 is left, and the containers, volumes and networks of others are the same"
    cd /; rm -rf "${folder:?}" ;;
  *) die "usage: see the top of this file" ;;
esac
