#!/usr/bin/env bash
# Breaks each step of the end-to-end test, one at a time, on a disposable copy of the stack (#38), and asks of each run:
# an exit code that is not 0, the expected step as the failed one, a trace and a screenshot. Each break changes one line
# of the copy and puts it back, so no edit can reach a commit. The copy is made by
# docs/milestone-2/028-api-authorization/evidence/local-copy.sh, with "npm ci" done in its web/e2e.
# Usage: bash docs/milestone-2/038-end-to-end-test/evidence/breaks.sh <folder> [B1 ... B5]
set -euo pipefail
copy=${1:?the folder of the copy}
shift
[ "$#" -gt 0 ] || set -- B1 B2 B3 B4 B5
# never the checkout: a break stays in a copy
[ ! -e "$copy/.git" ] || { echo "$copy is a checkout and not a copy"; exit 1; }
client="web/src/app/api/api-client.ts"
results="$copy/web/e2e/test-results"
log=$(mktemp)
file=
trap '[ -z "$file" ] || mv "$file.whole" "$file"; rm -f "$log"' EXIT

failed=0
for name in "$@"; do
  case "$name" in
    B1) file=$client; step='1. the administrator registers a motorcycle'; edit='s|/api/admin/motorcycles`, motorcycle)|/api/admin/broken`, motorcycle)|' ;;
    # the event is handled and nothing is stored
    B2) file=MotorcycleRental/docker-compose.yml; step='2. the administrator sees its notification'; edit='s|^\( *\)DOTNET_ENVIRONMENT: Production$|&\n\1Notifications__CutoffYear: "1999"|' ;;
    B3) file=$client; step='3. a new driver signs up and sends the photo'; edit='s|/cnh-image`, form|/broken`, form|' ;;
    B4) file=$client; step='4. the driver rents it'; edit='s|^\( *`${this.config.apiUrl}\)/api/rentals`,$|\1/api/broken`,|' ;;
    B5) file=$client; step='5. the driver returns it'; edit='s|/return`, dayOf(returnDate), {|/broken`, dayOf(returnDate), {|' ;;
    *) echo "no break $name"; exit 1 ;;
  esac
  file="$copy/$file"
  cp "$file" "$file.whole"
  sed -i "$edit" "$file"
  changed=$(diff "$file.whole" "$file" | grep -c '^>' || true)
  [ "$changed" = 1 ] || { echo "$name changed $changed lines"; exit 1; }

  echo "=== $name: expected to stop at \"$step\""
  diff "$file.whole" "$file" | sed 's/^/    /' || true
  code=0
  bash "$copy/MotorcycleRental/end-to-end.sh" > "$log" 2>&1 || code=$?
  mv "$file.whole" "$file"
  file=

  # the report of Playwright alone: the logs of the containers and the lines with a path of the machine are left out
  sed -n '/^Running /,/^--- last lines of the logs ---$/p' "$log" | grep -vE '^ +at |^--- last lines'
  traces=$(find "$results" -name trace.zip 2>/dev/null | wc -l)
  shots=$(find "$results" -name '*.png' 2>/dev/null | wc -l)
  # the header of a failure ends with the title of the failed step
  stopped=no
  grep -E '^ +[0-9]+\) ' "$log" | grep -qF "› $step" && stopped=yes
  echo "--- $name: exit $code, stopped at the step: $stopped, traces: $traces, screenshots: $shots"
  if [ "$code" != 0 ] && [ "$stopped" = yes ] && [ "$traces" -ge 1 ] && [ "$shots" -ge 1 ]; then
    echo "ok   $name"
  else
    echo "FAIL $name"
    failed=1
  fi
done
exit "$failed"
