#!/usr/bin/env bash
# The two statements of the list of the available ones, straight in the database at 100,000 motorcycles: as today,
# with the index only, and with the index and the total as "motorcycles minus active rentals" (exact, because the
# database keeps one active rental per motorcycle and a rental always has its motorcycle). No code of the API is changed.
set -eo pipefail
free='NOT EXISTS (SELECT 1 FROM "Rentals" r WHERE r."MotorcycleId" = m."Id" AND r."Status" = '"'Active'"')'
page="SELECT m.* FROM \"Motorcycles\" m WHERE $free ORDER BY m.\"Model\", m.\"Plate\" LIMIT 20 OFFSET 0;"
count="SELECT count(*)::int FROM \"Motorcycles\" m WHERE $free;"
minus="SELECT ((SELECT count(*) FROM \"Motorcycles\") - (SELECT count(*) FROM \"Rentals\" WHERE \"Status\" = 'Active'))::int;"
db() { docker exec -i bench39-db "$@"; }
echo "total today: $(db psql -qtAU postgres -d b100000i -c "$count")  total by the difference: $(db psql -qtAU postgres -d b100000i -c "$minus")"
printf 'variant\tclients\tper second\tmedian ms\tp95 ms\n'
run() { # name database statements
  printf '%s\n' "$3" | db sh -c 'cat > /tmp/q.sql; rm -rf /tmp/l; mkdir /tmp/l'
  for c in 1 10 50; do
    db sh -c "rm -f /tmp/l/*; cd /tmp/l && pgbench -n -M extended -U postgres -d $2 -f /tmp/q.sql -c $c -j 1 -T 4 -l > /dev/null 2>&1; cat /tmp/l/* | awk '{print \$3/1000}' | sort -n" \
      | awk -v n="$1" -v c="$c" '{v[NR]=$1} END {printf "%s\t%s\t%.0f\t%.1f\t%.1f\n", n, c, NR/4, v[int((NR+1)/2)], v[int(NR*0.95+0.5)]}'
  done
}
for round in 1 2; do
  run "today" b100000 "$count
$page"
  run "index" b100000i "$count
$page"
  run "index and difference" b100000i "$minus
$page"
done
