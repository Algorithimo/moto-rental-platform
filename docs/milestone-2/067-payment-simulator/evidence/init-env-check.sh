#!/usr/bin/env bash
# C2 of #67: init-env.sh with no file, twice, and over a file with the seven names of before. No container; a temporary
# folder, with values made there. Prints no value. Run from the repository root.
set -uo pipefail
script="$PWD/MotorcycleRental/init-env.sh"; work=$(mktemp -d); trap 'rm -rf "$work"' EXIT; cd "$work"; cp "$script" .
failed=0
expect() { if eval "$2"; then echo "PASS $1"; else echo "FAIL $1"; failed=1; fi; }
event='^PAYMENT_WEBHOOK_SECRET=whsec_[A-Za-z0-9+/]{32}$'
bytes() { sed -n 's/^PAYMENT_WEBHOOK_SECRET=whsec_//p' .env | base64 -d | wc -c; }

echo "== no file"
bash init-env.sh
expect "ten names with a value" '[ "$(grep -cE "^[A-Z_]+=.{8,}$" .env)" = 10 ]'
expect "the secret of the events has its prefix and 24 bytes in base64, with no sign of equality" 'grep -qE "$event" .env && [ "$(bytes)" = 24 ]'
expect "the other nine are 48 hexadecimal digits, all different" '[ "$(grep -v WEBHOOK .env | grep -oE "=[0-9a-f]{48}$" | sort -u | wc -l)" = 9 ]'

echo "== again"
cp .env one; bash init-env.sh
expect "the same file, byte for byte" 'cmp -s one .env'

echo "== over a file with the seven names of before #67"
sed -i '/^PAYMENT_/d' .env; cp .env old; bash init-env.sh
expect "the old lines are first, as they were" 'cmp -s <(head -n "$(wc -l < old)" .env) old'
expect "three names were added" '[ "$(grep -c "^PAYMENT_" .env)" = 3 ] && [ "$(wc -l < .env)" = "$(($(wc -l < old) + 3))" ]'
expect "the new secret of the events is another one, in the same form" 'grep -qE "$event" .env && ! cmp -s <(grep WEBHOOK one) <(grep WEBHOOK .env)'
[ $failed = 0 ] && echo "ALL PASS"; exit $failed
