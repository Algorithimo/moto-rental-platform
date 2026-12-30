#!/usr/bin/env bash
# The check of #29 on a copy of the local stack that shares nothing with the one of this machine: project i29, names i29*,
# ports 2xxxx, its own ".env". The stack starts with the images of main, stores a driver and a rental, and is updated to
# the branch over the same data. No token and no password is printed: only what was asked, the status and the sentence.
# Run from the repository root:
#   folder=$(bash <this file> make <commit of main>)      the copy, up
#   bash <this file> before <folder>                      the driver and the rental, with the code of main
#   bash <this file> change <folder> [commit]             the branch (HEAD) over the same data
#   bash <this file> after <folder>                       the checks
#   bash <this file> remove <folder>                      removes all of i29 and compares what belongs to others with before
set -euo pipefail
url=http://127.0.0.1:28080; unknown=11111111-1111-1111-1111-111111111111; bruno=22222222-2222-2222-2222-222222222222
export KEYCLOAK_URL=http://127.0.0.1:28180
die() { echo "$1" >&2; exit 1; }
others() {
  docker ps -a --format 'container {{.Names}}' | grep -v '^container i29' | sort || true
  docker volume ls --format 'volume {{.Name}}' | grep -v '^volume i29' | sort || true
  docker network ls --format 'network {{.Name}}' | grep -v '^network i29' | sort || true
}
unpack() { # <folder> <commit>
  git archive "$2" MotorcycleRental | tar -x -C "$1"
  sed -i -E -e '1i name: i29' -e 's/container_name: motorcycle_rental_/container_name: i29_/' -e 's/image: motorcycle-rental-/image: i29-/' \
    -e 's/"127\.0\.0\.1:([0-9]{4}):/"127.0.0.1:2\1:/' -e 's/"127\.0\.0\.1:15672:/"127.0.0.1:35672:/' -e 's/localhost:8180/localhost:28180/' "$1/MotorcycleRental/docker-compose.yml"
  ! grep -nE '"127\.0\.0\.1:([0-9]{4}|15672):|container_name: motorcycle|image: motorcycle' "$1/MotorcycleRental/docker-compose.yml" || die "the copy still has a name or a port of the real stack"
}
compose() { docker compose -p i29 --project-directory "$folder/MotorcycleRental" "$@"; }
up() { (cd "$folder/MotorcycleRental" && bash init-env.sh >/dev/null && docker compose up -d --build --wait api worker keycloak >&2); }
sql() { compose exec -T postgres psql -v ON_ERROR_STOP=1 -qtA -U postgres -d motorcycle_rental_dev "$@"; }
token() { bash "$folder/MotorcycleRental/get-token.sh" "$1"; }
field() { node -e 'let s="";process.stdin.on("data",d=>s+=d).on("end",()=>{let v=JSON.parse(s);for(const k of process.argv[1].split("."))v=v?.[k];console.log(v??"")})' "$1"; }
# ask <who> <method> <address> [body]: leaves the answer in $answer and prints the line, with the ids by their names
ask() {
  local who=$1 kind='application/json' shown="$3"; case "$3" in */cnh-image) kind='multipart/form-data; boundary=b' ;; esac
  answer=$(printf 'Authorization: Bearer %s' "${tokens[$who]}" | curl -s --max-time 60 -w '\n%{http_code}' -H @- -X "$2" ${4:+-H "Content-Type: $kind" --data-binary "$4"} "$url$3")
  local status=${answer##*$'\n'}; answer=${answer%$'\n'*}
  shown=${shown//$unknown/\{unknown\}}; shown=${shown//$bruno/\{driver of another person\}}
  [ -z "${driver:-}" ] || shown=${shown//$driver/\{the driver\}}; [ -z "${rental:-}" ] || shown=${shown//$rental/\{the rental\}}
  [ -z "${rental2:-}" ] || shown=${shown//$rental2/\{rental of another person\}}
  printf '%-14s %-66s %s %s\n' "$who" "$2 $shown" "$status" "$(field detail <<< "$answer")"
}
declare -A tokens
sign_in() { tokens[driver]=$(token driver); tokens[administrator]=$(token admin); }
ana='"name":"Driver One","cnpj":"12345678000195","birthDate":"1990-05-15","cnhNumber":"12345678901","cnhType":"A"'
photo=$'--b\r\nContent-Disposition: form-data; name="file"; filename="licence.png"\r\nContent-Type: image/png\r\n\r\nx\r\n--b--\r\n'
folder="${2:-}"
case "${1:-}" in
  make)
    [ -z "$(docker ps -a --format '{{.Names}}' | grep '^i29')$(docker volume ls -q | grep '^i29')" ] || die "something named i29 exists"
    folder=$(mktemp -d); others > "$folder/before"; unpack "$folder" "$2"; up; echo "$folder" ;;
  change) unpack "$folder" "${3:-HEAD}"; up ;;
  before)
    sign_in; echo "== With the code of main"
    ask administrator POST /api/admin/motorcycles '{"identifier":"MOTO-001","year":2024,"model":"Model A","plate":"ABC1D23"}'; m1=$(field data.id <<< "$answer")
    ask administrator POST /api/admin/motorcycles '{"identifier":"MOTO-002","year":2024,"model":"Model B","plate":"XYZ9K88"}'
    ask driver POST /api/drivers "{\"identifier\":\"DRV-001\",$ana}"; driver=$(field data.id <<< "$answer")
    ask driver POST /api/rentals "{\"driverId\":\"$driver\",\"motorcycleId\":\"$m1\",\"plan\":\"Days7\"}"; rental=$(field data.id <<< "$answer")
    ask driver GET "/api/drivers/$driver"
    printf 'driver=%s\nrental=%s\n' "$driver" "$rental" > "$folder/ids"
    printf 'day=%s\n' "$(sql -c 'select "ExpectedEndDate"::date from "Rentals"')" >> "$folder/ids" ;;
  after)
    . "$folder/ids"; sign_in; back="{\"returnDate\":\"$day\"}"
    echo "== After the update to the branch, over the same data"
    echo "last migration: $(sql -c 'select "MigrationId" from "__EFMigrationsHistory" order by 1 desc limit 1'); drivers with no person: $(sql -c 'select count(*) from "Drivers" where "Subject" is null')"
    echo "== The driver stored before belongs to nobody"
    ask driver GET /api/drivers/me; ask driver GET "/api/drivers/$driver"; ask driver GET "/api/rentals/$rental"
    ask driver POST /api/drivers "{$ana}"; ask driver POST /api/rentals "{\"motorcycleId\":\"$unknown\",\"plan\":\"Days7\"}"
    ask administrator GET "/api/drivers/$driver"; ask administrator GET "/api/rentals/$rental"
    echo "== The way out of PA-103: the sub of the person is written in the driver"
    sub=$(bash "$folder/MotorcycleRental/get-token.sh" driver --claims | sed -n 's/.*"sub":"\([^"]*\)".*/\1/p')
    sql -c "UPDATE \"Drivers\" SET \"Subject\" = '$sub' WHERE \"CNPJ\" = '12345678000195'"
    ask driver GET /api/drivers/me; [ "$(field data.id <<< "$answer")" = "$driver" ] || die "me is another driver"
    ask driver POST /api/drivers "{\"identifier\":\"DRV-001\",$ana}"
    ask driver GET "/api/drivers/$driver"; ask driver GET /api/drivers/by-identifier/DRV-001; ask driver GET "/api/rentals/driver/$driver"
    ask driver POST "/api/rentals/$rental/return" "$back"
    echo "== Against a driver of another person, written by SQL, each address that takes an id"
    sql <<SQL
insert into "Drivers" select (jsonb_populate_record(d, jsonb_build_object('Id', '$bruno', 'Identifier', '$bruno', 'Subject', 'another-person', 'CNPJ', '98765432000110', 'CNHNumber', '10987654321', 'CNHImageUrl', null))).* from "Drivers" d;
insert into "Rentals" select (jsonb_populate_record(r, jsonb_build_object('Id', '33333333-3333-3333-3333-333333333333', 'DriverId', '$bruno', 'Status', 'Active', 'ReturnDate', null, 'FinalAmount', null, 'PenaltyAmount', null, 'AdditionalAmount', null))).* from "Rentals" r;
SQL
    rental2=33333333-3333-3333-3333-333333333333; wrong=0
    while read -r method address body; do
      about=$bruno; case "$address" in /api/rentals/ID*) about=$rental2 ;; esac
      case "$body" in photo) body=$photo ;; back) body=$back ;; esac
      ask driver "$method" "${address/ID/$about}" "$body"; one=$(field detail <<< "$answer")
      ask driver "$method" "${address/ID/$unknown}" "$body"; [ "$one" = "$(field detail <<< "$answer")" ] || wrong=1
    done <<'ROWS'
GET /api/drivers/ID
GET /api/drivers/by-identifier/ID
POST /api/drivers/ID/cnh-image photo
GET /api/rentals/ID
GET /api/rentals/driver/ID
POST /api/rentals/ID/simulate-return back
POST /api/rentals/ID/return back
ROWS
    [ $wrong = 0 ] || die "another's and unknown are told apart"
    echo "photo and state of the other: $(sql -c "select coalesce(d.\"CNHImageUrl\", 'no photo') || ', ' || r.\"Status\" || ', final amount ' || coalesce(r.\"FinalAmount\"::text, 'none') from \"Drivers\" d join \"Rentals\" r on r.\"DriverId\" = d.\"Id\" where d.\"Id\" = '$bruno'")"
    ask administrator GET "/api/drivers/$bruno"; ask administrator GET "/api/rentals/$rental2"; ask administrator POST "/api/rentals/$rental2/return" "$back"
    echo "== The document of the API"
    curl -s "$url/swagger/v1/swagger.json" | node -e 'let s="";process.stdin.on("data",d=>s+=d).on("end",()=>{const d=JSON.parse(s),c=d.components.schemas;console.log("GET /api/drivers/me:",!!d.paths["/api/drivers/me"]?.get);for(const n of ["CreateDriverRequest","CreateRentalRequest"])console.log(n+":",Object.keys(c[n].properties).join(", "))})' ;;
  remove)
    compose down --volumes --remove-orphans 2>/dev/null
    docker rmi i29-api i29-worker >/dev/null 2>&1 || true
    [ -z "$(docker ps -a --format '{{.Names}}' | grep '^i29')$(docker volume ls -q | grep '^i29')$(docker network ls --format '{{.Name}}' | grep '^i29')$(docker images -q 'i29*')" ] || die "something of i29 is left"
    echo "nothing of i29 is left"
    others | diff "$folder/before" - && echo "the containers, volumes and networks of others are the same"
    rm -rf "${folder:?}" ;;
  *) die "usage: make <commit> | before <folder> | change <folder> [commit] | after <folder> | remove <folder>" ;;
esac
