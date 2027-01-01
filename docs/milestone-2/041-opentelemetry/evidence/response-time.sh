#!/usr/bin/env bash
# C7 of #41: the measurement of perf/README.md on this machine, with the telemetry off and on, three runs of each, one
# after the other in turns. A database and a dashboard of its own, removed at the end. A local number says nothing about NFR-16.
# Run from the repository root, in Git Bash on Windows: bash docs/milestone-2/041-opentelemetry/evidence/response-time.sh
set -euo pipefail
root=$(pwd -W 2>/dev/null || pwd) out=$(cd "$(mktemp -d)" && { pwd -W 2>/dev/null || pwd; }) secret=$(head -c 16 /dev/urandom | od -An -tx1 | tr -d ' \n') pids=()
finish() { for pid in "${pids[@]}"; do kill "$pid" 2>/dev/null || true; done; docker rm -f i41-perf-db i41-perf-telemetry >/dev/null 2>&1 || true; rm -rf "$out" "$root/summary.json"; }
trap finish EXIT
docker run -d --name i41-perf-db -e POSTGRES_PASSWORD="$secret" -p 127.0.0.1:45999:5432 postgres:16-alpine >/dev/null
docker run -d --name i41-perf-telemetry -e ASPIRE_DASHBOARD_TELEMETRY_OPTOUT=true -p 127.0.0.1:45890:18890 mcr.microsoft.com/aspire/dashboard:17.0.1 >/dev/null
node docs/tools/test-issuer.mjs 45180 7200 >/dev/null & pids+=($!)
dotnet publish MotorcycleRental/src/MotorcycleRental.Api -c Release -o "$out/api" >/dev/null
[ -f "$out/api/MotorcycleRental.Api.dll" ] || { echo "nothing was published"; exit 1; }
until docker exec i41-perf-db pg_isready -h 127.0.0.1 -U postgres >/dev/null 2>&1; do sleep 1; done
for run in 1 2 3; do for telemetry in off on; do
  address=; [ "$telemetry" = off ] || address=http://127.0.0.1:45890
  (cd "$out/api" && ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS=http://127.0.0.1:45080 Database__MigrateOnStartup=true Messaging__Provider=None \
    ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=45999;Database=perf;Username=postgres;Password=$secret" \
    Authentication__Issuer=http://127.0.0.1:45180 Authentication__RequireHttpsMetadata=false RateLimit__PermitsPerMinute=6000 \
    Telemetry__OtlpEndpoint=$address exec dotnet MotorcycleRental.Api.dll >/dev/null 2>&1) & api=$!; pids+=($api)
  until curl -sf -o /dev/null http://127.0.0.1:45080/health/ready; do sleep 1; done
  MSYS_NO_PATHCONV=1 docker run --rm -v "$root:/work" -w /work -e BASE_URL=http://host.docker.internal:45080 -e ISSUER_URL=http://host.docker.internal:45180 \
    -e PERMITS_PER_MINUTE=6000 grafana/k6:2.4.0 run --quiet perf/response-time.js >/dev/null 2>&1 || true
  echo "== run $run, telemetry $telemetry"; node perf/report.mjs summary.json | grep '^|' || true
  kill "$api"; wait "$api" 2>/dev/null || true
  ! curl -s -o /dev/null http://127.0.0.1:45080/health || { echo "the API of this run did not stop"; exit 1; }
done; done
