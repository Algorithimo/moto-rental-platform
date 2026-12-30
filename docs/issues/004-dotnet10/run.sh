#!/usr/bin/env bash
# Characterization run: empty database, API started from the build of one target framework, the scenario,
# what the consumer stored, the schema that the API created, and a start with no broker reachable.
# The database and the broker are containers of the run, on free ports of 127.0.0.1 with passwords made
# up for it, and they are removed at the end. It needs Docker and a build; no password file and no stack.
# Usage (from the repository root; give two runs that go on together different names):
#   bash docs/issues/004-dotnet10/run.sh net10.0 before
set -euo pipefail
die() { echo "$*" >&2; exit 1; }
# every Docker command has a limit; --foreground, so that Ctrl+C still reaches what runs inside it
d() { timeout --foreground -k 5 60 docker "$@"; }
[ $# -eq 2 ] || die "usage: bash docs/issues/004-dotnet10/run.sh <framework> <name>"
TFM="$1"; NAME="$2"
for a in "$TFM" "$NAME"; do [[ "$a" =~ ^[A-Za-z0-9._-]+$ ]] || die "only letters, digits, '.', '_' and '-' in an argument: '$a'"; done
ROOT="$(pwd -W 2>/dev/null || pwd)"; OUT="${OUT_DIR:-$ROOT/docs/issues/004-dotnet10/evidence}"
API="MotorcycleRental/src/MotorcycleRental.Api"; DLL="$ROOT/$API/bin/Debug/$TFM/MotorcycleRental.Api.dll"
# Since #22 the consumer is a process of its own, started next to the API for the scenario.
WORKER="MotorcycleRental/src/MotorcycleRental.Worker"; WDLL="$ROOT/$WORKER/bin/Debug/$TFM/MotorcycleRental.Worker.dll"
for f in "$DLL" "$WDLL"; do [ -f "$f" ] || die "not built: $f (run dotnet build first)"; done
d info >/dev/null 2>&1 || die "Docker is not answering"
# the images of the local stack: one place for their version
image() {
  local lines; lines=$(grep -E "^ *image: $1:" "$ROOT/MotorcycleRental/docker-compose.yml" | tr -d '\r') || true
  [ "$(echo "$lines" | grep -c .)" = 1 ] || die "expected one line 'image: $1:' in docker-compose.yml"
  echo "$lines" | awk '{print $2}'
}
PG_IMAGE=$(image postgres); MQ_IMAGE=$(image rabbitmq)
for i in "$PG_IMAGE" "$MQ_IMAGE"; do
  d image inspect "$i" >/dev/null 2>&1 || timeout --foreground -k 5 300 docker pull -q "$i" >/dev/null || die "could not pull $i"
done
mkdir -p "$OUT"; OUT="$(cd "$OUT" && pwd)"
FILES=("$NAME-responses.json" "$NAME-database.txt" "$NAME-schema.sql" "$NAME-no-broker.txt")
# an old file of this name must not look like the result of a run that fails
for f in "${FILES[@]}"; do rm -f "${OUT:?}/${f:?}"; done

random() { od -An -N"${1:-16}" -tx1 /dev/urandom | tr -d ' \n'; }
RUN="characterization-$(random 6)"; PGPW=$(random); MQPW=$(random); DONE=no; WORK=
echo "run $RUN"
stop() {
  local w; w=$(cat "/proc/$1/winpid" 2>/dev/null || true)
  kill "$1" 2>/dev/null || true
  [ -z "$w" ] || taskkill //PID "$w" //F >/dev/null 2>&1 || true
  wait "$1" 2>/dev/null || true
}
cleanup() {
  local status=$? p i ids
  trap '' INT TERM HUP
  set +e
  for p in $(jobs -p); do stop "$p"; done
  # by label and not by a saved id: it also finds a container whose creation was never answered
  for i in 1 2 3 last; do
    ids=$(d ps -aq --filter "label=characterization-run=$RUN") && [ -z "$ids" ] && break
    if [ $i = last ]; then
      echo "containers of $RUN may be left; remove them with:" >&2
      echo "  docker rm --force --volumes \$(docker ps -aq --filter label=characterization-run=$RUN)" >&2
      [ $DONE = yes ] && echo "the four files were recorded" >&2
      [ $status -ne 0 ] || status=1
    else
      [ -z "$ids" ] || d rm --force --volumes $ids >/dev/null 2>&1
      sleep 1
    fi
  done
  [ $DONE = yes ] || for p in "${FILES[@]}"; do rm -f "${OUT:?}/${p:?}"; done
  cd "$ROOT"
  [ -z "$WORK" ] || rm -rf "${WORK:?}"
  exit $status
}
trap cleanup EXIT
trap 'exit 130' INT; trap 'exit 143' TERM; trap 'exit 129' HUP
# The API and the worker write logs/ and temp-storage/ under the folder they start in.
WORK=$(mktemp -d)

# The secrets go by the name of the variable alone, so no command line holds them.
POSTGRES_PASSWORD=$PGPW d run -d --pull never --name "$RUN-db" --label "characterization-run=$RUN" \
  -e POSTGRES_PASSWORD -p 127.0.0.1::5432 "$PG_IMAGE" >/dev/null || die "the database could not be started"
RABBITMQ_DEFAULT_PASS=$MQPW d run -d --pull never --name "$RUN-broker" --label "characterization-run=$RUN" \
  -e RABBITMQ_DEFAULT_USER=admin -e RABBITMQ_DEFAULT_PASS -p 127.0.0.1::5672 "$MQ_IMAGE" >/dev/null || die "the broker could not be started"

running() { [ "$(d inspect -f '{{.State.Running}}' "$RUN-$1" 2>/dev/null)" = true ]; }
alive() { kill -0 "$1" 2>/dev/null; }
# wait_for <what> <seconds> <still there> <ready>: a limit by the clock, and no wait for what has stopped
wait_for() {
  local end=$((SECONDS + $2))
  until $4; do
    $3 || die "$1 stopped"
    [ $SECONDS -lt $end ] || die "$1 was not ready in $2 s"
    sleep 1
  done
}
# by TCP: on the socket PostgreSQL answers during its initialisation too
db_ready() { d exec "$RUN-db" pg_isready -q -h 127.0.0.1 -U postgres >/dev/null 2>&1; }
broker_ready() { d exec "$RUN-broker" rabbitmq-diagnostics -q check_port_connectivity >/dev/null 2>&1; }
wait_for "the database" 60 "running db" db_ready
wait_for "the broker" 120 "running broker" broker_ready
port() { local p; p=$(d port "$RUN-$1" "$2" | head -n 1 | tr -d '\r') || die "the $3 stopped"; echo "${p##*:}"; }
PGPORT=$(port db 5432/tcp database); MQPORT=$(port broker 5672/tcp broker)
echo "database on 127.0.0.1:$PGPORT, broker on 127.0.0.1:$MQPORT"

export ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=$PGPORT;Database=characterization;Username=postgres;Password=$PGPW;Trust Server Certificate=true"
export Messaging__Provider=RabbitMQ RabbitMQ__HostName=127.0.0.1 RabbitMQ__Port="$MQPORT" RabbitMQ__UserName=admin RabbitMQ__Password="$MQPW"
# the API asks the system for a free port and says in its log which one it got
# Since #28 the API believes only a token: here one of a test issuer, which gives it to the scenario.
node "$ROOT/docs/tools/test-issuer.mjs" > "$WORK/issuer.txt" &
IPID=$!
issuer_alive() { alive "$IPID"; }
issuer_ready() { [ -s "$WORK/issuer.txt" ]; }
wait_for "the test issuer" 20 issuer_alive issuer_ready
ISSUER=$(tr -d '\r' < "$WORK/issuer.txt")
export Authentication__Issuer="$ISSUER" Authentication__MetadataAddress="$ISSUER/.well-known/openid-configuration" Authentication__RequireHttpsMetadata=false
listening() { grep -o 'Now listening on: http://127\.0\.0\.1:[0-9]*' "$1" | head -n 1 | grep -o 'http.*' || true; }
start_api() { # <log>; the log is emptied first, so an older one is never read
  : > "$1"
  cd "$WORK"
  ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://127.0.0.1:0 dotnet "$DLL" --contentRoot "$ROOT/$API" > "$1" 2>&1 &
  PID=$!
  cd "$ROOT"
}
api_ready() { URL=$(listening "$ALOG"); [ -n "$URL" ] && curl -s -o /dev/null --max-time 5 "$URL/health"; }
api_alive() { alive "$APID"; }
worker_alive() { alive "$WPID"; }
worker_ready() { grep -q 'Motorcycle Event Consumer started' "$WLOG"; }
ALOG="$OUT/.api-$NAME.log"; WLOG="$OUT/.worker-$NAME.log"
start_api "$ALOG"; APID=$PID
wait_for "the API" 60 api_alive api_ready
: > "$WLOG"
cd "$WORK"
DOTNET_ENVIRONMENT=Development dotnet "$WDLL" --contentRoot "$ROOT/$WORKER" > "$WLOG" 2>&1 &
WPID=$!
cd "$ROOT"
wait_for "the worker" 60 worker_alive worker_ready

check_all() {
  api_alive || die "the API stopped"
  worker_alive || die "the worker stopped"
  running db || die "the database stopped"
  running broker || die "the broker stopped"
}
timeout --foreground -k 5 180 node docs/issues/004-dotnet10/scenario.mjs "$URL" "$ISSUER" > "$WORK/$NAME-responses.json" || { sleep 1; check_all; die "the scenario failed"; } # a killed process takes a moment to be seen as gone
sql() { d exec "$RUN-db" psql -U postgres -d characterization -t -A -v ON_ERROR_STOP=1 -c "$1" || die "a query on the database failed"; }
# Since #56 the events pass through a table; a build from before it has none, and nothing is printed.
has_outbox() { local r; r=$(sql "select to_regclass('\"OutboxMessages\"') is not null") || exit 1; [ "$r" = t ]; }
outbox() {
  has_outbox || return 0
  echo "events in the outbox: sent, waiting:"
  sql 'select count("SentAt"), count(*) - count("SentAt") from "OutboxMessages"'
}
check_all
# Wait until no event waits. One that is never sent is a behaviour to record, so the limit is no failure.
if has_outbox; then
  end=$((SECONDS + 60))
  while [ $SECONDS -lt $end ]; do
    waiting=$(sql 'select count(*) - count("SentAt") from "OutboxMessages"') || break
    [ "$waiting" != 0 ] || break
    sleep 1
  done
fi
sleep 5
check_all
{ echo "events stored by the consumer (year, count):"; sql 'select "Year", count(*) from "MotorcycleEvents" group by 1 order by 1'; echo "rows: motorcycles, drivers, rentals:"; sql 'select (select count(*) from "Motorcycles"), (select count(*) from "Drivers"), (select count(*) from "Rentals")'; outbox; } > "$WORK/$NAME-database.txt"
d exec "$RUN-db" pg_dump -U postgres -s characterization | grep -v -E '^(--|\\(un)?restrict|$)' > "$WORK/$NAME-schema.sql" || die "the schema could not be read"
stop "$APID"
stop "$WPID"
# start with no broker reachable: the port is one where nothing listens
if (exec 3<>/dev/tcp/127.0.0.1/5999) 2>/dev/null; then die "something listens on 127.0.0.1:5999"; fi
L="$OUT/.api-$NAME-nobroker.log"
RabbitMQ__Port=5999 start_api "$L"
ALIVE=yes; HEALTH=000; POST=none
for i in $(seq 1 40); do
  URL=$(listening "$L")
  [ -z "$URL" ] || HEALTH=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 "$URL/health") || true
  [ "$HEALTH" = "200" ] && break
  alive $PID || { ALIVE=no; break; }
  sleep 1
done
[ "$HEALTH" != "200" ] || POST=$(curl -s -o /dev/null -w "%{http_code}" --max-time 60 -H "Authorization: Bearer $(curl -s --max-time 5 "$ISSUER/token?role=admin")" -H "Content-Type: application/json" -d '{"identifier":"MOTO-NB","year":2024,"model":"Model N","plate":"NOB1R23"}' "$URL/api/admin/motorcycles") || true
for i in $(seq 1 90); do alive $PID || { ALIVE=no; break; }; sleep 1; done
{ echo "start with no broker reachable:"; echo "health answered: $HEALTH"; echo "registration of a motorcycle answered: $POST"; echo "process alive 90 seconds later: $ALIVE"; echo "log, consumer reported a fatal error: $(grep -c 'Fatal error in MotorcycleEventConsumer' "$L")"; echo "log, host announced it is shutting down: $(grep -c -i 'Application is shutting down' "$L")"; echo "log, exception types: $(grep -o -E '[A-Za-z]+Exception' "$L" | sort -u | tr '\n' ' ')"; outbox; } > "$WORK/$NAME-no-broker.txt"
stop $PID
# the four files appear together, and only for a run that reached its end
for f in "${FILES[@]}"; do mv "$WORK/$f" "$OUT/$f"; done
DONE=yes
echo "done $NAME"
