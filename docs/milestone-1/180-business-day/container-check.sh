#!/usr/bin/env bash
# Runs an image of the API as a container whose machine is in a given time zone, against a PostgreSQL of its own, and
# prints the day of the machine, the day a new rental starts, and the late fee of a return at 22:00 of the last day.
# Usage: bash docs/milestone-1/180-business-day/container-check.sh <image> <time zone of the machine> [Business:TimeZone]
set -eu
export MSYS_NO_PATHCONV=1
IMAGE="$1"; ZONE="$2"; NET=wt180-check; PASSWORD=$(node -p 'crypto.randomUUID()'); URL=http://127.0.0.1:18080
trap 'docker rm -f wt180-check-api wt180-check-db >/dev/null 2>&1; docker network rm $NET >/dev/null 2>&1' EXIT
docker network create $NET >/dev/null
docker run -d --name wt180-check-db --network $NET -e POSTGRES_PASSWORD="$PASSWORD" postgres:16-alpine >/dev/null
until docker exec wt180-check-db pg_isready -h 127.0.0.1 -U postgres >/dev/null 2>&1; do sleep 1; done
SETTING=(); [ $# -ge 3 ] && SETTING=(-e "Business__TimeZone=$3")
docker run -d --name wt180-check-api --network $NET -p 127.0.0.1:18080:8080 -e TZ="$ZONE" "${SETTING[@]}" -e Database__MigrateOnStartup=true \
  -e ConnectionStrings__DefaultConnection="Host=wt180-check-db;Username=postgres;Password=$PASSWORD" "$IMAGE" >/dev/null
echo "image $IMAGE, machine in $ZONE, Business:TimeZone ${3:-as versioned}"
for i in $(seq 1 60); do
  curl -sf "$URL/health/ready" >/dev/null && break
  if [ "$(docker inspect -f '{{.State.Running}}' wt180-check-api)" = false ]; then
    echo "  the API stopped, exit code $(docker inspect -f '{{.State.ExitCode}}' wt180-check-api)"
    docker logs wt180-check-api 2>&1 | grep -m1 -E 'Unhandled exception'; exit 0
  fi
  sleep 1
done
echo "  now: $(date -u +%FT%TZ); the machine says $(docker exec wt180-check-api date '+%F %T %Z')"
URL=$URL node --input-type=module <<'JS'
const post = async (path, body) => (await (await fetch(process.env.URL + path, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) })).json()).data;
const m = await post('/api/admin/motorcycles', { identifier: 'M1', year: 2024, model: 'A', plate: 'ABC1D23' });
const d = await post('/api/drivers', { identifier: 'D1', name: 'Driver One', cnpj: '12345678000195', birthDate: '1990-05-15', cnhNumber: '12345678901', cnhType: 'A' });
const r = await post('/api/rentals', { driverId: d.id, motorcycleId: m.id, plan: 'Days7' });
console.log('  a rental created now starts on', r.startDate);
const returnDate = r.expectedEndDate.slice(0, 10) + 'T22:00:00-03:00';
const s = await post(`/api/rentals/${r.id}/simulate-return`, { returnDate });
console.log(`  a return on the last day, sent as ${returnDate}: additional ${s.additionalAmount}, penalty ${s.penaltyAmount}, returnDate ${s.returnDate}`);
JS
