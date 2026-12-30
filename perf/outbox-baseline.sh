#!/usr/bin/env bash
# How the outbox behaves under a small load (issue #195, docs/outbox-baseline.md). Local only.
# Builds the solution, starts the API and the worker against the postgres and rabbitmq of the Compose file, in a
# database and a virtual host of their own, registers motorcycles with k6, writes the table and removes what it made.
#
#   bash perf/outbox-baseline.sh [report.md]      the report goes to the file, or to the screen
#
# Exit code other than 0 when a check fails. Settings by environment variable, with the values of the baseline:
#   POLLING_INTERVAL_SECONDS 1   LOW_RATE 2   HIGH_RATE 20   STEADY_SECONDS 60   BURST 200   IDLE_SECONDS 60
#   DATA_PATH (file that keeps the measured values, none by default)   API_PORT 5068   API_BIND 127.0.0.1
#   ENV_FILE MotorcycleRental/.env (the passwords of the Compose services)
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
REPORT="${1:-}"
case "$REPORT" in ''|/*|[A-Za-z]:*) ;; *) REPORT="$PWD/$REPORT" ;; esac
DATA_PATH="${DATA_PATH:-}"
case "$DATA_PATH" in ''|/*|[A-Za-z]:*) ;; *) DATA_PATH="$PWD/$DATA_PATH" ;; esac
cd "$ROOT"

POLLING_INTERVAL_SECONDS="${POLLING_INTERVAL_SECONDS:-1}"
BATCH_SIZE=20
LOW_RATE="${LOW_RATE:-2}"
HIGH_RATE="${HIGH_RATE:-20}"
STEADY_SECONDS="${STEADY_SECONDS:-60}"
BURST="${BURST:-200}"
IDLE_SECONDS="${IDLE_SECONDS:-60}"
API_PORT="${API_PORT:-5068}"
API_BIND="${API_BIND:-127.0.0.1}"
PERMITS_PER_MINUTE=1000000
K6_IMAGE=grafana/k6:2.4.0
DB=motorcycle_rental_outbox_baseline   # never the development database: it is dropped
VHOST=outbox-baseline
PG=motorcycle_rental_db
MQ=motorcycle_rental_rabbitmq
URL="http://127.0.0.1:$API_PORT"

say() { echo "outbox-baseline: $*" >&2; }
die() { say "$*"; exit 1; }
sql() { docker exec -i "$PG" psql -U postgres -d "${2:-$DB}" -v ON_ERROR_STOP=1 -q -t -A -c "$1" | tr -d '\r'; }

ENV_FILE="${ENV_FILE:-MotorcycleRental/.env}"
[ -f "$ENV_FILE" ] || die "$ENV_FILE is missing: run bash MotorcycleRental/init-env.sh and start postgres and rabbitmq"
docker exec "$PG" pg_isready -U postgres >/dev/null 2>&1 || die "PostgreSQL is not accepting connections: start the Compose dependencies and wait"
docker exec "$MQ" rabbitmq-diagnostics -q check_port_connectivity >/dev/null 2>&1 || die "RabbitMQ is not accepting connections: start the Compose dependencies and wait"
! curl -s -o /dev/null "$URL/health" || die "something already answers on port $API_PORT: set API_PORT"

say "building"
dotnet build MotorcycleRental/src/MotorcycleRental.Api -c Release >&2
dotnet build MotorcycleRental/src/MotorcycleRental.Worker -c Release >&2

WORK="$(mktemp -d)"
API_PID=""
WORKER_PID=""
ISSUER_PID=""
# only the processes this script started
stop() {
  [ -n "$1" ] || return 0
  local windows
  windows=$(cat "/proc/$1/winpid" 2>/dev/null || true)
  kill "$1" 2>/dev/null || true
  if [ -n "$windows" ]; then taskkill //PID "$windows" //F >/dev/null 2>&1 || true; fi
  wait "$1" 2>/dev/null || true
}
cleanup() {
  local code=$?
  stop "$WORKER_PID"
  stop "$API_PID"
  stop "$ISSUER_PID"
  sql "DROP DATABASE IF EXISTS $DB WITH (FORCE)" postgres >/dev/null || say "the database $DB was not dropped"
  docker exec "$MQ" rabbitmqctl -q delete_vhost "$VHOST" >/dev/null 2>&1 || say "the virtual host $VHOST was not deleted"
  if [ "$code" -ne 0 ]; then
    say "failed; the last lines of the logs:"
    tail -n 15 "$WORK/api.log" "$WORK/worker.log" >&2 2>/dev/null || true
  fi
  rm -rf "$WORK"
}
trap cleanup EXIT

sql "DROP DATABASE IF EXISTS $DB WITH (FORCE)" postgres >/dev/null
sql "CREATE DATABASE $DB" postgres >/dev/null
docker exec "$MQ" rabbitmqctl -q add_vhost "$VHOST" >/dev/null
docker exec "$MQ" rabbitmqctl -q set_permissions -p "$VHOST" admin ".*" ".*" ".*" >/dev/null

# The passwords are read here and passed by environment; nothing prints them
case "$ENV_FILE" in /*|[A-Za-z]:*) ;; *) ENV_FILE="./$ENV_FILE" ;; esac
set -a; . "$ENV_FILE"; set +a
export ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=5432;Database=$DB;Username=postgres;Password=$POSTGRES_PASSWORD;Trust Server Certificate=true"
export Messaging__Provider=RabbitMQ RabbitMQ__HostName=127.0.0.1 RabbitMQ__UserName=admin RabbitMQ__Password="$RABBITMQ_PASSWORD" RabbitMQ__VirtualHost="$VHOST"

# The API believes the token of a test issuer; one token of the administrator for the whole run
node docs/tools/test-issuer.mjs 0 $((4 * 3600)) > "$WORK/issuer.txt" &
ISSUER_PID=$!
for _ in $(seq 1 20); do [ -s "$WORK/issuer.txt" ] && break; sleep 1; done
[ -s "$WORK/issuer.txt" ] || die "the test issuer did not start"
ISSUER="$(tr -d '\r' < "$WORK/issuer.txt")"
export Authentication__Issuer="$ISSUER" Authentication__RequireHttpsMetadata=false
TOKEN="$(curl -sf "$ISSUER/token?role=admin")"
export TOKEN

start_worker() {
  cd "$ROOT/MotorcycleRental/src/MotorcycleRental.Worker/bin/Release/net10.0"
  DOTNET_ENVIRONMENT=Production Outbox__PollingIntervalSeconds="$POLLING_INTERVAL_SECONDS" Outbox__BatchSize="$BATCH_SIZE" \
    dotnet MotorcycleRental.Worker.dll >> "$WORK/worker.log" 2>&1 &
  WORKER_PID=$!
  cd "$ROOT"
}

cd MotorcycleRental/src/MotorcycleRental.Api/bin/Release/net10.0
ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS="http://$API_BIND:$API_PORT" Database__MigrateOnStartup=true RateLimit__PermitsPerMinute="$PERMITS_PER_MINUTE" \
  dotnet MotorcycleRental.Api.dll > "$WORK/api.log" 2>&1 &
API_PID=$!
cd "$ROOT"
for _ in $(seq 1 90); do
  [ "$(curl -s -o /dev/null -w '%{http_code}' "$URL/health/ready" || true)" = "200" ] && break
  kill -0 "$API_PID" 2>/dev/null || die "the API stopped"
  sleep 1
done
[ "$(curl -s -o /dev/null -w '%{http_code}' "$URL/health/ready" || true)" = "200" ] || die "the API is not ready"
start_worker
for _ in $(seq 1 60); do
  grep -q 'Motorcycle Event Consumer started' "$WORK/worker.log" && break
  kill -0 "$WORKER_PID" 2>/dev/null || die "the worker stopped"
  sleep 1
done
grep -q 'Motorcycle Event Consumer started' "$WORK/worker.log" || die "the consumer of the worker did not start"

# run_part <key> <variables of k6...>: runs k6, then waits until the line is empty and every event is notified
SCRIPTS="$(cd perf && (pwd -W 2>/dev/null || pwd))"
run_part() {
  local key="$1"; shift
  local variables=()
  for variable in "$@"; do variables+=(-e "$variable"); done
  say "part $key"
  MSYS_NO_PATHCONV=1 docker run --rm --add-host=host.docker.internal:host-gateway -v "$SCRIPTS:/work:ro" \
    -e BASE_URL="http://host.docker.internal:$API_PORT" -e PART="$key" -e TOKEN "${variables[@]}" \
    "$K6_IMAGE" run --quiet /work/outbox-baseline.js > "$WORK/k6-$key.json"
  for _ in $(seq 1 240); do
    [ "$(sql 'select count(*) from "OutboxMessages" m where "SentAt" is null or not exists (select 1 from "MotorcycleEvents" e where e."SourceEventId" = m."Id")')" = "0" ] && return 0
    sleep 0.5
  done
  say "part $key: the line was not empty, or a notification was missing, two minutes after the load"
}

run_part warm COUNT=10 WATCH_SECONDS=2
run_part low RATE="$LOW_RATE" SECONDS="$STEADY_SECONDS"
run_part high RATE="$HIGH_RATE" SECONDS="$STEADY_SECONDS"
run_part burst COUNT="$BURST" WATCH_SECONDS=30

sql 'select coalesce(json_agg(row_to_json(r)), '\''[]'\'') from (
  select m."Id" as id, split_part(m."Payload"->>'\''Identifier'\'', '\''-'\'', 2) as part, m."Attempts" as attempts,
         extract(epoch from m."OccurredAt") * 1000 as "occurredAt", extract(epoch from m."SentAt") * 1000 as "sentAt",
         extract(epoch from min(e."ProcessedAt")) * 1000 as "notifiedAt", count(e."Id") as notifications
  from "OutboxMessages" m left join "MotorcycleEvents" e on e."SourceEventId" = m."Id"
  group by m."Id") r' > "$WORK/events.json"
sql 'select count(*) from "MotorcycleEvents" e where not exists (select 1 from "OutboxMessages" m where m."Id" = e."SourceEventId")' > "$WORK/orphans.json"

# Idle: only the worker runs, and the database logs each statement of this database alone (the setting goes with
# the database when it is dropped). The worker is restarted so that its connections have the setting.
say "idle for $IDLE_SECONDS s"
stop "$WORKER_PID"; WORKER_PID=""
stop "$API_PID"; API_PID=""
cp "$WORK/worker.log" "$WORK/worker-load.log"
sql "ALTER DATABASE $DB SET log_statement = 'all'" postgres >/dev/null
start_worker
sleep 10
FROM="$(docker exec "$PG" date -u +%Y-%m-%dT%H:%M:%SZ)"
sleep "$IDLE_SECONDS"
UNTIL="$(docker exec "$PG" date -u +%Y-%m-%dT%H:%M:%SZ)"
docker logs --since "$FROM" --until "$UNTIL" "$PG" > "$WORK/postgres-idle.log" 2>&1
STATEMENTS=$(grep -c -E 'LOG:  (statement|execute [^:]*):' "$WORK/postgres-idle.log" || true)
ROUNDS=$(grep -c 'SELECT pg_try_advisory_xact_lock(' "$WORK/postgres-idle.log" || true)
echo "{\"seconds\": $IDLE_SECONDS, \"statements\": $STATEMENTS, \"rounds\": $ROUNDS}" > "$WORK/idle.json"
stop "$WORKER_PID"; WORKER_PID=""
# the log of the load only: what was published
mv "$WORK/worker-load.log" "$WORK/worker.log"

cat > "$WORK/parts.json" <<EOF
[{"key": "low", "name": "Steady, low", "load": "$LOW_RATE per second for $STEADY_SECONDS s"},
 {"key": "high", "name": "Steady, near the batch", "load": "$HIGH_RATE per second for $STEADY_SECONDS s"},
 {"key": "burst", "name": "Burst", "load": "$BURST, one user, one after the other"}]
EOF

# Conditions of the run: nothing that names the machine or its user
COMMIT="$(git rev-parse --short HEAD)"
[ -z "$(git status --porcelain -- MotorcycleRental perf)" ] || COMMIT="$COMMIT, with changes not committed"
MACHINE="$(node -e 'const os = require("node:os"); console.log(`${os.cpus()[0].model.trim()}, ${os.cpus().length} logical processors, ${Math.round(os.totalmem() / 2 ** 30)} GB of memory, ${os.type()} ${os.release()}`)')"
DOCKER="$(docker version --format '{{.Server.Version}}') with $(docker info --format '{{.NCPU}}') processors and $(docker info --format '{{.MemTotal}}' | awk '{ printf "%.1f", $1 / 1073741824 }') GiB"
cat > "$WORK/conditions.json" <<EOF
{"Date": "$(date -u +'%Y-%m-%d %H:%M UTC')",
 "Commit": "$COMMIT",
 "Machine": "$MACHINE",
 "Docker (PostgreSQL, RabbitMQ and k6 run in it)": "$DOCKER",
 "API and worker": "Release build, .NET SDK $(dotnet --version), on the machine, outside Docker",
 "PostgreSQL": "$(sql 'show server_version')",
 "RabbitMQ": "$(docker exec "$MQ" rabbitmqctl -q version | tr -d '\r')",
 "k6": "$K6_IMAGE",
 "Outbox": "PollingIntervalSeconds $POLLING_INTERVAL_SECONDS, BatchSize $BATCH_SIZE, MaxRetryDelaySeconds default",
 "Limit of requests of the API, raised for the run": "$PERMITS_PER_MINUTE per minute"}
EOF

node perf/outbox-baseline.mjs build "$(cd "$WORK" && (pwd -W 2>/dev/null || pwd))" "$WORK/data.json"
[ -z "$DATA_PATH" ] || cp "$WORK/data.json" "$DATA_PATH"
code=0
node perf/outbox-baseline.mjs report "$WORK/data.json" > "$WORK/report.md" || code=$?
if [ -n "$REPORT" ]; then cp "$WORK/report.md" "$REPORT"; fi
cat "$WORK/report.md"
exit "$code"
