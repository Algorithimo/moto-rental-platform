#!/usr/bin/env bash
# An environment of its own: one database server and one API for each amount of motorcycles, on a network of
# their own, with no port published. Since #28 beside each API runs a test issuer, on the loopback of that API. Needs the image bench39-api, built from MotorcycleRental/. Take down: down.sh.
set -eo pipefail
cd "$(dirname "$0")"
tools="$(cd ../../../tools && (pwd -W 2>/dev/null || pwd))"
password="$(openssl rand -hex 12)"
sizes="${SIZES:-300 10000 30000 100000 100000i}"
docker network create bench39 > /dev/null
# --shm-size: with the 64 MB that Docker gives, parallel queries at 100,000 motorcycles fail under load
docker run -d --name bench39-db --network bench39 --cpuset-cpus 2,3 --shm-size "${SHM:-1g}" -e POSTGRES_PASSWORD="$password" \
  postgres:16-alpine -c shared_preload_libraries=pg_stat_statements -c max_connections=600 > /dev/null
until docker exec bench39-db pg_isready -h 127.0.0.1 -U postgres -q; do sleep 1; done
for n in $sizes; do
  docker exec bench39-db psql -qU postgres -c "create database b$n"
  docker run -d --name "bench39-api-$n" --network bench39 --cpuset-cpus 0,1 \
    -e "ConnectionStrings__DefaultConnection=Host=bench39-db;Database=b$n;Username=postgres;Password=$password" \
    -e Database__MigrateOnStartup=true -e RateLimit__PermitsPerMinute=0 \
    -e Authentication__Issuer=http://127.0.0.1:9000 -e Authentication__RequireHttpsMetadata=false bench39-api > /dev/null
  MSYS_NO_PATHCONV=1 docker run -d --name "bench39-issuer-$n" --network "container:bench39-api-$n" --cpuset-cpus 4,5 \
    -v "$tools:/tools:ro" node:22 node /tools/test-issuer.mjs 9000 86400 > /dev/null
done
for n in $sizes; do
  until docker logs "bench39-api-$n" 2>&1 | grep -q "migrations applied"; do sleep 1; done
  docker exec -i bench39-db psql -qtU postgres -d "b$n" -v ON_ERROR_STOP=1 -v n="${n%i}" < seed.sql
  docker exec bench39-db psql -qU postgres -d "b$n" -c 'create extension pg_stat_statements'
done
# The one that ends in "i" has the index that the list of the available ones could use
case "$sizes" in *i) docker exec bench39-db psql -qU postgres -d "b$n" -c 'create index on "Motorcycles" ("Model","Plate")' -c 'vacuum analyze "Motorcycles"';; esac
