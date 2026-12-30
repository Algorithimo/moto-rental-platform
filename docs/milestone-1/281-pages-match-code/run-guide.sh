#!/usr/bin/env bash
# Runs every request of the guide of the API against the API and the worker of the build, on a database and a
# broker of the run, on 127.0.0.1 with passwords made up for it. It follows docs/issues/004-dotnet10/run.sh.
# It needs Docker and a build. The evidence is written only by a run with no difference.
# Usage (from the repository root): bash docs/milestone-1/281-pages-match-code/run-guide.sh [guide] [evidence file]
set -euo pipefail
die() { echo "$*" >&2; exit 1; }
d() { timeout --foreground -k 5 60 docker "$@"; }
ROOT="$(pwd -W 2>/dev/null || pwd)"
HERE=docs/milestone-1/281-pages-match-code
GUIDE="${1:-MotorcycleRental/docs/Guia_API.md}"; OUT="${2:-$HERE/evidence/02-guide-run.txt}"
API=MotorcycleRental/src/MotorcycleRental.Api; DLL="$ROOT/$API/bin/Debug/net10.0/MotorcycleRental.Api.dll"
WORKER=MotorcycleRental/src/MotorcycleRental.Worker; WDLL="$ROOT/$WORKER/bin/Debug/net10.0/MotorcycleRental.Worker.dll"
for f in "$DLL" "$WDLL"; do [ -f "$f" ] || die "not built: $f (run dotnet build first)"; done
d info >/dev/null 2>&1 || die "Docker is not answering"
image() { grep -E "^ *image: $1:" MotorcycleRental/docker-compose.yml | tr -d '\r' | awk '{print $2}'; }
PG_IMAGE=$(image postgres); MQ_IMAGE=$(image rabbitmq)

random() { od -An -N"${1:-16}" -tx1 /dev/urandom | tr -d ' \n'; }
RUN="guide-$(random 6)"; PGPW=$(random); MQPW=$(random); WORK=
echo "run $RUN"
stop() {
  local w; w=$(cat "/proc/$1/winpid" 2>/dev/null || true)
  kill "$1" 2>/dev/null || true
  [ -z "$w" ] || taskkill //PID "$w" //F >/dev/null 2>&1 || true
  wait "$1" 2>/dev/null || true
}
cleanup() {
  local status=$? p ids
  trap '' INT TERM HUP
  set +e
  for p in $(jobs -p); do stop "$p"; done
  ids=$(d ps -aq --filter "label=guide-run=$RUN")
  [ -z "$ids" ] || d rm --force --volumes $ids >/dev/null 2>&1
  if [ -n "$(d ps -aq --filter "label=guide-run=$RUN")" ]; then
    echo "containers of $RUN are left; remove them with: docker rm --force --volumes \$(docker ps -aq --filter label=guide-run=$RUN)" >&2
    status=1
  fi
  [ -z "$WORK" ] || rm -rf "${WORK:?}"
  exit $status
}
trap cleanup EXIT
trap 'exit 130' INT; trap 'exit 143' TERM; trap 'exit 129' HUP
WORK=$(mktemp -d)

free_port() { node -e "const s=require('net').createServer().listen(0,'127.0.0.1',()=>{console.log(s.address().port);s.close()})"; }
# the port of the database is fixed, because the database is stopped and started again during the run
PGPORT=$(free_port)
POSTGRES_PASSWORD=$PGPW d run -d --name "$RUN-db" --label "guide-run=$RUN" \
  -e POSTGRES_PASSWORD -p "127.0.0.1:$PGPORT:5432" "$PG_IMAGE" >/dev/null || die "the database could not be started"
RABBITMQ_DEFAULT_PASS=$MQPW d run -d --name "$RUN-broker" --label "guide-run=$RUN" \
  -e RABBITMQ_DEFAULT_USER=admin -e RABBITMQ_DEFAULT_PASS -p 127.0.0.1::5672 "$MQ_IMAGE" >/dev/null || die "the broker could not be started"
wait_for() { # <what> <seconds> <command>
  local end=$((SECONDS + $2))
  until "$3"; do
    [ $SECONDS -lt $end ] || { tail -n 15 "$ALOG" "$WLOG" 2>/dev/null | cut -c1-300 >&2; die "$1 was not ready in $2 s"; }
    sleep 1
  done
}
db_ready() { d exec "$RUN-db" pg_isready -q -h 127.0.0.1 -U postgres >/dev/null 2>&1; }
broker_ready() { d exec "$RUN-broker" rabbitmq-diagnostics -q check_port_connectivity >/dev/null 2>&1; }
wait_for "the database" 60 db_ready
wait_for "the broker" 120 broker_ready
MQPORT=$(d port "$RUN-broker" 5672/tcp | head -n 1 | tr -d '\r'); MQPORT=${MQPORT##*:}

export ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=$PGPORT;Database=guide;Username=postgres;Password=$PGPW"
export Messaging__Provider=RabbitMQ RabbitMQ__HostName=127.0.0.1 RabbitMQ__Port="$MQPORT" RabbitMQ__UserName=admin RabbitMQ__Password="$MQPW"
export Database__MigrateOnStartup=true
# the tokens of the run, from a test issuer: they live longer than the run
node docs/tools/test-issuer.mjs 0 3600 > "$WORK/issuer.txt" &
issuer_ready() { [ -s "$WORK/issuer.txt" ]; }
ALOG="$WORK/api.log"; WLOG="$WORK/worker.log"; : > "$ALOG"; : > "$WLOG"
wait_for "the test issuer" 20 issuer_ready
ISSUER=$(tr -d '\r' < "$WORK/issuer.txt")
export Authentication__Issuer="$ISSUER" Authentication__RequireHttpsMetadata=false
# as Production the log does not say the port, so it is chosen here
URL="http://127.0.0.1:$(free_port)"
cd "$WORK"
ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS="$URL" dotnet "$DLL" --contentRoot "$ROOT/$API" > "$ALOG" 2>&1 &
cd "$ROOT"
api_ready() { curl -sf -o /dev/null --max-time 5 "$URL/health/ready"; }
wait_for "the API" 60 api_ready
cd "$WORK"
DOTNET_ENVIRONMENT=Production dotnet "$WDLL" --contentRoot "$ROOT/$WORKER" > "$WLOG" 2>&1 &
cd "$ROOT"
# the notification asked by the guide proves that the worker is up

status=0
timeout --foreground -k 5 300 node "$HERE/run-guide.mjs" "$GUIDE" "$URL" "$ALOG" "$RUN-db" "$ISSUER" > "$WORK/result.txt" || status=$?
cat "$WORK/result.txt"
if [ $status -eq 0 ]; then mkdir -p "$(dirname "$OUT")"; cp "$WORK/result.txt" "$OUT"; fi
exit $status
