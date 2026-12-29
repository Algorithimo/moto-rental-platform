#!/usr/bin/env bash
# trips.mjs on each database, with an API of its own that reaches the database through the relay.
set -eo pipefail
here="$(cd "$(dirname "$0")" && (pwd -W 2>/dev/null || pwd))"
password="$(docker inspect bench39-db --format '{{range .Config.Env}}{{println .}}{{end}}' | sed -n 's/^POSTGRES_PASSWORD=//p' | tr -d '\r')"
printf 'motorcycles\tpath\ttwo trips\tdelay\tbefore\tcount\tbetween\tpage\tafter\ttotal\tserver\tpage bytes\tanswer bytes\n'
for n in ${SIZES:-300 10000 100000 100000i}; do
  for path in ${PATHS:-/api/motorcycles/available /api/admin/motorcycles}; do
    # a new one for each path: the connections of the last one died with its relay
    docker run -d --name bench39-traced --network bench39 --cpuset-cpus 0,1 \
      -e "ConnectionStrings__DefaultConnection=Host=bench39-relay;Database=b$n;Username=postgres;Password=$password;SSL Mode=Disable" \
      -e RateLimit__PermitsPerMinute=0 bench39-api > /dev/null
    printf '%s\t' "$n"
    MSYS_NO_PATHCONV=1 docker run --rm --name bench39-relay --network bench39 --cpuset-cpus 4,5 -v "$here:/work:ro" \
      node:22 node /work/trips.mjs http://bench39-traced:8080 "$path" "${REQUESTS:-60}" "${DELAY:-0}"
    docker rm -f bench39-traced > /dev/null
  done
done
