#!/usr/bin/env bash
# One round. The environment is the one of up.sh.
set -eo pipefail
here="$(cd "$(dirname "$0")" && (pwd -W 2>/dev/null || pwd))"
for n in ${SIZES:-300 10000 30000 100000 100000i}; do
  TOKEN="$(docker exec "bench39-issuer-$n" curl -sf 'http://127.0.0.1:9000/token?role=admin')"
  export TOKEN
  MSYS_NO_PATHCONV=1 docker run --rm --network bench39 --cpuset-cpus 4,5 -v "$here:/work:ro" \
    -e BASE_URL="http://bench39-api-$n:8080" -e LABEL="$n" -e TOKEN -e LISTS -e CLIENTS -e SECONDS="${CELL:-4}" \
    grafana/k6:2.4.0 run -q --no-usage-report /work/lists.js 2>&1 | grep -v '^$'
done
