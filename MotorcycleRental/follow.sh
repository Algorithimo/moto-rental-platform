#!/usr/bin/env bash
# Finds the traces of one rental or of one motorcycle in the logs of the API and of the worker, and prints each one in
# the order of time, with its lines and its address in the dashboard (docs/follow-a-rental.md).
# Usage: bash MotorcycleRental/follow.sh <id of the rental or of the motorcycle>
# A trace has no such id (D261): the log has both in one line. What the containers logged is lost when they are made again.
set -euo pipefail
cd "$(dirname "$0")"

[[ $# -eq 1 && $1 =~ ^[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}$ ]] ||
  { echo "usage: bash follow.sh <id of the rental or of the motorcycle>, as 00000000-0000-0000-0000-000000000000" >&2; exit 2; }
dashboard=${DASHBOARD_URL:-http://localhost:18888}

# One line of both logs as "time, service, trace, message"; a line in another form, as one of a stack trace, is left out.
lines() {
  docker compose logs --no-color --no-log-prefix --timestamps "$1" 2>&1 | tr -d '\r' | sed -nE "$2"
}
all=$(
  # [12:00:00 INF] <trace> <message>
  lines api 's/^([^ ]+) \[[^]]*\] ([0-9a-f]{32})? *(.*)$/\1\tapi\t\2\t\3/p'
  # info: <class>[0] => SpanId:<span>, TraceId:<trace>, ParentId:<span> <message>
  lines worker 's/^([^ ]+) [a-z]+: [^ ]+\[[0-9]+\] (=> SpanId:[^ ]+ TraceId:([0-9a-f]{32}), ParentId:[^ ]+ )?(.*)$/\1\tworker\t\3\t\4/p'
)

printf '%s\n' "$all" | LC_ALL=C sort -s -t $'\t' -k1,1 | awk -F '\t' -v id="${1,,}" -v dashboard="$dashboard" '
  { line[NR] = $0 }
  index(tolower($4), id) { found = 1; if ($3 == "") alone[NR] = 1; else if (!($3 in of)) { of[$3] = 1; order[++traces] = $3 } }
  function show(n,  f) { split(line[n], f, "\t"); printf "  %s  %-6s  %s\n", substr(f[1], 12, 12), f[2], f[4] }
  END {
    if (!found) { print "No line of the logs has " id "." > "/dev/stderr"; exit 1 }
    for (t = 1; t <= traces; t++) {
      printf "Trace %d: %s/traces/detail/%s\n", t, dashboard, order[t]
      for (n = 1; n <= NR; n++) { split(line[n], f, "\t"); if (f[3] == order[t]) show(n) }
    }
    for (n in alone) { if (!told++) print "Lines with no trace:"; show(n) }
  }'
