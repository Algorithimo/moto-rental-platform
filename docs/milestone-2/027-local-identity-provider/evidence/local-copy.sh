#!/usr/bin/env bash
# A copy of the local stack that shares nothing with the one of this machine: names i27*, ports plus 20000,
# project i27, its own ".env". Every check of #27 that starts a container runs in it.
# Run from the repository root:
#   folder=$(bash <this file> make [commit])     a new temporary folder with that commit (HEAD); prints it
#   bash <this file> change <folder> [commit]    puts another commit in the same folder and keeps its ".env"
#   bash <this file> remove <folder>             removes all of i27 and compares what belongs to others with before
set -euo pipefail
die() { echo "$1" >&2; exit 1; }
mine() { docker ps -aq --filter label=com.docker.compose.project=i27; }

others() {
  docker ps -a --format 'container {{.Names}} {{.State}}' | grep -v '^container i27' | sort || true
  docker volume ls --format 'volume {{.Name}}' | grep -v '^volume i27' | sort || true
  docker network ls --format 'network {{.Name}}' | grep -v '^network i27' | sort || true
  docker images --format 'image {{.Repository}}:{{.Tag}}' | grep -vE '^image (i27|quay.io/keycloak/)' | sort || true
}

unpack() { # <folder> <commit>
  # "web" is there since #31: an older commit has no such folder
  git archive "$2" MotorcycleRental $(git ls-tree -d --name-only "$2" web) | tar -x -C "$1"
  cd "$1/MotorcycleRental"
  sed -i -E -e '1i name: i27' -e 's/container_name: motorcycle_rental_/container_name: i27_/' \
    -e 's/image: motorcycle-rental-/image: i27-/' \
    -e 's/"127\.0\.0\.1:(4200|5432|5050|5672|8080|8180|8090|8091):/"127.0.0.1:2\1:/; s/"127\.0\.0\.1:15672:/"127.0.0.1:35672:/; s/"127\.0\.0\.1:18888:/"127.0.0.1:38888:/; s/"127\.0\.0\.1:10000:/"127.0.0.1:30000:/' \
    -e 's#KC_HOSTNAME: http://localhost:8180#KC_HOSTNAME: http://localhost:28180#' \
    -e 's#Authentication__Issuer: http://localhost:8180#Authentication__Issuer: http://localhost:28180#' \
    -e 's#API_URL: http://localhost:8080#API_URL: http://localhost:28080#' \
    -e 's#OIDC_ISSUER: http://localhost:8180#OIDC_ISSUER: http://localhost:28180#' \
    -e 's#(Cors__AllowedOrigins__0: http://localhost):4200#\1:24200#' docker-compose.yml
  sed -i -E 's/-p motorcycle-rental-smoke/-p i27/; s/localhost:(4200|8080|8180|8090)/localhost:2\1/; s/127\.0\.0\.1:4200/127.0.0.1:24200/' smoke-test.sh
  [ ! -f get-token.sh ] || sed -i 's/127\.0\.0\.1:8180/127.0.0.1:28180/' get-token.sh
  # every published port and every fixed name of the copy has to be the one of the copy
  ! grep -nE '"127\.0\.0\.1:(4200|5432|5050|5672|15672|18888|10000|8080|8180|8090|8091):|container_name: motorcycle|image: motorcycle' docker-compose.yml || die "the copy still has a name or a port of the real stack"
}

case "${1:-}" in
  make)
    [ -z "$(mine)" ] || die "there are containers of i27 already"
    [ -z "$(docker ps -a --format '{{.Names}}' | grep '^i27')" ] || die "a container named i27 exists"
    [ -z "$(docker volume ls -q | grep '^i27_')" ] || die "a volume of i27 exists"
    for port in 24200 25432 25050 25672 35672 38888 30000 28080 28180 28090 28091; do
      ! (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null || die "the port $port is taken"
    done
    folder=$(mktemp -d); others > "$folder/before"
    (unpack "$folder" "${2:-HEAD}")
    echo "$folder" ;;
  change) (unpack "$2" "${3:-HEAD}") ;;
  remove)
    docker compose -p i27 down --volumes --remove-orphans 2>/dev/null
    docker rmi i27-api i27-worker i27-payment-simulator i27-web >/dev/null 2>&1 || true
    [ -z "$(docker ps -a --format '{{.Names}}' | grep '^i27')$(docker volume ls -q | grep '^i27')$(docker network ls --format '{{.Name}}' | grep '^i27')$(docker images -q 'i27*')" ] || die "something of i27 is left"
    echo "nothing of i27 is left"
    others | diff "$2/before" - && echo "the containers, volumes, networks and images of others are the same"
    rm -rf "${2:?}" ;;
  *) die "usage: bash local-copy.sh make [commit] | change <folder> [commit] | remove <folder>" ;;
esac
