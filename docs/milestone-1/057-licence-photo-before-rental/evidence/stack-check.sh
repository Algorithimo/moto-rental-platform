#!/usr/bin/env bash
# The check of #57 on a copy of the local stack, already up, with ports of its own (see result.md).
# Usage: bash stack-check.sh <folder "MotorcycleRental" of the copy> <port of the API>
# It prints status and body of each step. No token and no password is printed.
set -euo pipefail
cd "$1"
API="http://127.0.0.1:$2"
admin=$(bash get-token.sh admin)
driver=$(bash get-token.sh driver)
work=$(mktemp -d); trap 'rm -rf "${work:?}"' EXIT
printf '%s' iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg== | base64 -d > "$work/licence.png"

# call <token> <curl arguments>: prints the status, a replay when it is one, and the body; keeps the body in $body
call() {
  local token=$1 status; shift
  status=$(curl -s -o "$work/body" -D "$work/headers" -w '%{http_code}' -H "Authorization: Bearer $token" "$@")
  body=$(cat "$work/body")
  echo "HTTP $status"
  grep -i '^Idempotency-Replayed' "$work/headers" | tr -d '\r' || true
  echo "$body"
}
json() { printf '%s' "$body" | node -e "let t='';process.stdin.on('data',d=>t+=d).on('end',()=>console.log(JSON.parse(t)$1))"; }
post() { local token=$1 path=$2 data=$3; shift 3; call "$token" -X POST "$API$path" -H 'Content-Type: application/json' -d "$data" "$@"; }
sql() { docker compose exec -T postgres psql -U postgres -d motorcycle_rental_dev -t -A -c "$1" | tr -d '\r'; }
rentals() { echo "rows in Rentals: $(sql 'select count(*) from "Rentals"')"; }

echo "## 1. Two motorcycles, and a driver who signs up"
post "$admin" /api/admin/motorcycles '{"identifier":"MOTO-571","year":2024,"model":"Model A","plate":"ABC1D23"}'; m1=$(json .data.id)
post "$admin" /api/admin/motorcycles '{"identifier":"MOTO-572","year":2024,"model":"Model B","plate":"XYZ9K88"}'; m2=$(json .data.id)
post "$driver" /api/drivers '{"name":"Driver One","cnpj":"12345678000195","birthDate":"1990-05-15","cnhNumber":"12345678901","cnhType":"A"}'; id=$(json .data.id)

echo "## 2. Rent with key K"
rent="{\"motorcycleId\":\"$m1\",\"plan\":\"Days7\"}"
post "$driver" /api/rentals "$rent" -H 'Idempotency-Key: k-57'; rentals

echo "## 3. Send a PNG"
call "$driver" -X POST "$API/api/drivers/$id/cnh-image" -F "file=@$(cygpath -m "$work/licence.png");type=image/png"
call "$driver" "$API/api/drivers/me"

echo "## 4. Rent with K again, then with a new key"
post "$driver" /api/rentals "$rent" -H 'Idempotency-Key: k-57'; rentals
post "$driver" /api/rentals "$rent" -H 'Idempotency-Key: k-57-new'; rental=$(json .data.id); start=$(json .data.startDate.slice\(0,10\)); rentals

echo "## 5. The reference of the photo cleared by SQL: read, simulate, return on the first day, rent again"
sql "update \"Drivers\" set \"CNHImageUrl\" = null"
call "$driver" "$API/api/rentals/$rental"
post "$driver" "/api/rentals/$rental/simulate-return" "{\"returnDate\":\"$start\"}"
post "$driver" "/api/rentals/$rental/return" "{\"returnDate\":\"$start\"}"
post "$driver" /api/rentals "{\"motorcycleId\":\"$m2\",\"plan\":\"Days7\"}"; rentals

echo "## 6. The photo sent again, the storage stopped, and a rental"
call "$driver" -X POST "$API/api/drivers/$id/cnh-image" -F "file=@$(cygpath -m "$work/licence.png");type=image/png"
docker compose stop storage 2>&1
post "$driver" /api/rentals "{\"motorcycleId\":\"$m2\",\"plan\":\"Days7\"}"; rentals

echo "## 7. The description of POST /api/rentals in the document of the API"
curl -s "$API/swagger/v1/swagger.json" | node -e "let t='';process.stdin.on('data',d=>t+=d).on('end',()=>console.log(JSON.parse(t).paths['/api/rentals'].post.description))" | grep -i photo
