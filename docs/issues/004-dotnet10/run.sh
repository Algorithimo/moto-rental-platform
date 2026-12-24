#!/usr/bin/env bash
# Characterization run: empty database, API started from the build of one target framework, the scenario,
# what the consumer stored, the schema that the API created, and a start with no broker reachable.
# Usage (from the repository root, with postgres and rabbitmq of the Compose file up):
#   bash docs/issues/004-dotnet10/run.sh net9.0 before
set -u
TFM="$1"; NAME="$2"; ROOT="$(pwd)"; OUT="${OUT_DIR:-$ROOT/docs/issues/004-dotnet10/evidence}"
API="MotorcycleRental/src/MotorcycleRental.Api"; DLL="bin/Debug/$TFM/MotorcycleRental.Api.dll"
# Since #22 the consumer is a process of its own, started next to the API for the scenario.
WORKER="MotorcycleRental/src/MotorcycleRental.Worker"; WDLL="bin/Debug/$TFM/MotorcycleRental.Worker.dll"
mkdir -p "$OUT"
# Since #15 the settings files carry no credential: they come from the file the Compose file reads.
[ -f "$ROOT/MotorcycleRental/.env" ] || { echo "MotorcycleRental/.env is missing: run bash MotorcycleRental/init-env.sh and start the Compose dependencies"; exit 1; }
set -a; . "$ROOT/MotorcycleRental/.env"; set +a
export ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;Database=motorcycle_rental_dev;Username=postgres;Password=$POSTGRES_PASSWORD;Trust Server Certificate=true"
export Messaging__Provider=RabbitMQ RabbitMQ__HostName=localhost RabbitMQ__UserName=admin RabbitMQ__Password="$RABBITMQ_PASSWORD"
docker exec motorcycle_rental_db pg_isready -U postgres >/dev/null 2>&1 || { echo "PostgreSQL is not accepting connections: start the Compose dependencies and wait"; exit 1; }
docker exec motorcycle_rental_rabbitmq rabbitmq-diagnostics -q check_port_connectivity >/dev/null 2>&1 || { echo "RabbitMQ is not accepting connections: start the Compose dependencies and wait"; exit 1; }
# Since #56 the events pass through a table; a build from before it has none, and nothing is printed.
outbox() {
  [ "$(docker exec motorcycle_rental_db psql -U postgres -d motorcycle_rental_dev -t -A -c "select to_regclass('\"OutboxMessages\"') is not null")" = "t" ] || return 0
  echo "events in the outbox: sent, waiting:"
  docker exec motorcycle_rental_db psql -U postgres -d motorcycle_rental_dev -t -A -c 'select count("SentAt"), count(*) - count("SentAt") from "OutboxMessages"'
}
stop() { kill "$1" 2>/dev/null; W=$(cat /proc/$1/winpid 2>/dev/null); [ -n "$W" ] && taskkill //PID "$W" //F >/dev/null 2>&1; wait "$1" 2>/dev/null; }
docker exec motorcycle_rental_db psql -U postgres -q -c "DROP DATABASE IF EXISTS motorcycle_rental_dev WITH (FORCE)" >/dev/null
cd "$API"
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://127.0.0.1:5067 dotnet "$DLL" > "$OUT/.api-$NAME.log" 2>&1 &
PID=$!
for i in $(seq 1 60); do curl -s -o /dev/null http://127.0.0.1:5067/health && break; sleep 1; done
cd "$ROOT/$WORKER"
DOTNET_ENVIRONMENT=Development dotnet "$WDLL" > "$OUT/.worker-$NAME.log" 2>&1 &
WPID=$!
cd "$ROOT"
sleep 3
node docs/issues/004-dotnet10/scenario.mjs http://127.0.0.1:5067 > "$OUT/$NAME-responses.json"
sleep 5
{ echo "events stored by the consumer (year, count):"; docker exec motorcycle_rental_db psql -U postgres -d motorcycle_rental_dev -t -A -c 'select "Year", count(*) from "MotorcycleEvents" group by 1 order by 1'; echo "rows: motorcycles, drivers, rentals:"; docker exec motorcycle_rental_db psql -U postgres -d motorcycle_rental_dev -t -A -c 'select (select count(*) from "Motorcycles"), (select count(*) from "Drivers"), (select count(*) from "Rentals")'; outbox; } > "$OUT/$NAME-database.txt"
docker exec motorcycle_rental_db pg_dump -U postgres -s motorcycle_rental_dev | grep -v -E '^(--|\\(un)?restrict|$)' > "$OUT/$NAME-schema.sql"
stop $PID
stop $WPID
# start with no broker reachable: the port is one where nothing listens
cd "$API"
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://127.0.0.1:5067 RabbitMQ__Port=5999 dotnet "$DLL" > "$OUT/.api-$NAME-nobroker.log" 2>&1 &
PID=$!
ALIVE=yes; HEALTH=000; POST=none
for i in $(seq 1 40); do HEALTH=$(curl -s -o /dev/null -w "%{http_code}" http://127.0.0.1:5067/health); [ "$HEALTH" = "200" ] && break; kill -0 $PID 2>/dev/null || { ALIVE=no; break; }; sleep 1; done
[ "$HEALTH" = "200" ] && POST=$(curl -s -o /dev/null -w "%{http_code}" --max-time 60 -H "Content-Type: application/json" -d '{"identifier":"MOTO-NB","year":2024,"model":"Model N","plate":"NOB1R23"}' http://127.0.0.1:5067/api/admin/motorcycles)
for i in $(seq 1 90); do kill -0 $PID 2>/dev/null || { ALIVE=no; break; }; sleep 1; done
cd "$ROOT"
L="$OUT/.api-$NAME-nobroker.log"
{ echo "start with no broker reachable:"; echo "health answered: $HEALTH"; echo "registration of a motorcycle answered: $POST"; echo "process alive 90 seconds later: $ALIVE"; echo "log, consumer reported a fatal error: $(grep -c 'Fatal error in MotorcycleEventConsumer' "$L")"; echo "log, host announced it is shutting down: $(grep -c -i 'Application is shutting down' "$L")"; echo "log, exception types: $(grep -o -E '[A-Za-z]+Exception' "$L" | sort -u | tr '\n' ' ')"; outbox; } > "$OUT/$NAME-no-broker.txt"
stop $PID
echo "done $NAME"
