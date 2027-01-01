#!/usr/bin/env bash
# The self-check of MotorcycleRental/follow.sh, with no stack: a "docker" of the test, first in the PATH, answers the logs.
# The lines have the form of the ones of the Compose stack (evidence/follow.txt). Run from the repository root.
set -euo pipefail
folder=$(mktemp -d); trap 'rm -rf "$folder"' EXIT
rental=11111111-2222-3333-4444-555555555555
made=$(printf 'a%.0s' {1..32}); returned=$(printf 'b%.0s' {1..32}); other=$(printf 'c%.0s' {1..32})
cat > "$folder/api" <<END
2027-01-01T10:00:03.000000000Z [10:00:03 INF] $returned Rental returned: $rental
2027-01-01T10:00:01.000000000Z [10:00:01 INF] $made Rental created: $rental
2027-01-01T10:00:01.500000000Z [10:00:01 INF] $made Request completed: POST /api/rentals - Status: 201
2027-01-01T10:00:02.000000000Z [10:00:02 INF] $other Rental created: 99999999-2222-3333-4444-555555555555
   at a line of a stack trace with $rental
END
cat > "$folder/worker" <<END
2027-01-01T10:00:04.000000000Z info: A.ChargeRequester[0] The provider accepted the charge of rental $rental: answered 201
2027-01-01T10:00:05.000000000Z info: A.Consumer[0] => SpanId:0000000000000001, TraceId:$returned, ParentId:0000000000000002 Seen by the worker
END
printf '#!/usr/bin/env bash\ncat "%s/${@: -1}"\n' "$folder" > "$folder/docker"; chmod +x "$folder/docker"

want="Trace 1: http://localhost:18888/traces/detail/$made
  10:00:01.000  api    | Rental created: $rental
  10:00:01.500  api    | Request completed: POST /api/rentals - Status: 201
Trace 2: http://localhost:18888/traces/detail/$returned
  10:00:03.000  api    | Rental returned: $rental
  10:00:05.000  worker | Seen by the worker
Lines with no trace:
  10:00:04.000  worker | The provider accepted the charge of rental $rental: answered 201"
got=$(PATH="$folder:$PATH" bash MotorcycleRental/follow.sh "$rental")
[ "$got" = "$want" ] || { diff <(echo "$want") <(echo "$got"); exit 1; }
echo "ok: each trace of the id, in the order of time, with its lines; the line with no trace apart"

code=0; PATH="$folder:$PATH" bash MotorcycleRental/follow.sh 22222222-2222-3333-4444-555555555555 >/dev/null 2>&1 || code=$?
[ "$code" = 1 ] || { echo "FAIL: an id of no line ended with $code"; exit 1; }
echo "ok: an id of no line ends with 1"
for wrong in "" abc "$rental; echo" "$rental extra"; do
  code=0; PATH="$folder:$PATH" bash MotorcycleRental/follow.sh "$wrong" >/dev/null 2>&1 || code=$?
  [ "$code" = 2 ] || { echo "FAIL: \"$wrong\" ended with $code"; exit 1; }
done
echo "ok: what is not an id is refused with 2"
printf '#!/usr/bin/env bash\nexit 7\n' > "$folder/docker"
code=0; PATH="$folder:$PATH" bash MotorcycleRental/follow.sh "$rental" >/dev/null 2>&1 || code=$?
[ "$code" = 7 ] || { echo "FAIL: with compose failing it ended with $code"; exit 1; }
echo "ok: when Compose fails, its error is the answer"
