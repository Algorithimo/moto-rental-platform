#!/usr/bin/env bash
# V7 of #27: init-env.sh repeated, with a file of before, and interrupted. No container; a temporary folder. Prints no value.
# Run from the repository root: bash docs/milestone-2/027-local-identity-provider/evidence/init-env-check.sh
set -uo pipefail
script="$PWD/MotorcycleRental/init-env.sh"; work=$(mktemp -d); trap 'rm -rf "$work"' EXIT; cd "$work"; cp "$script" .
failed=0
expect() { if eval "$2"; then echo "PASS $1"; else echo "FAIL $1"; failed=1; fi; }
names() { grep -oE '^[A-Z_]+=.{8,}' .env | cut -d= -f1 | tr '\n' ' '; }

echo "== no file"
bash init-env.sh; expect "seven names with a value" '[ "$(names | wc -w)" = 7 ]'
expect "every value has letters and digits only" '! grep -E "^[A-Z_]+=" .env | grep -qvE "^[A-Z_]+=[0-9a-f]{48}$"'
cp .env one; echo "== again"
bash init-env.sh; expect "the same file, byte for byte" 'cmp -s one .env'

echo "== the file of before, with no final line break, a comment and a value with spaces around"
printf '# mine\nPOSTGRES_PASSWORD=%s\nRABBITMQ_PASSWORD = "%s"\nPGADMIN_PASSWORD=%s' old1old1 old2old2 old3old3 > .env; cp .env old
bash init-env.sh; expect "the old lines are the first four, as they were" 'cmp -s <(head -n 4 .env) <(cat old; echo)'
expect "four names were added" '[ "$(tail -n +5 .env | wc -l)" = 4 ]'

echo "== one name with an empty value"
sed -i -E 's/^(TEST_DRIVER_PASSWORD)=.*/\1=/' .env; cp .env old
bash init-env.sh; expect "it has a value, once" '[ "$(grep -cE "^TEST_DRIVER_PASSWORD=" .env)" = 1 ] && grep -qE "^TEST_DRIVER_PASSWORD=[0-9a-f]{48}$" .env'
expect "the other lines did not change" 'cmp -s <(grep -v TEST_DRIVER old) <(grep -v TEST_DRIVER .env)'

echo "== made to fail before the rename"
sed -i '/^TEST_ADMIN/d' .env; cp .env old
sed 's/^mv .*/exit 1/' init-env.sh > broken.sh
bash broken.sh; echo "exit $?"; expect "the old file is whole" 'cmp -s old .env'
echo "== killed before the rename (no trap runs)"
sed 's/^mv .*/kill -9 $$/' init-env.sh > broken.sh
{ bash broken.sh; } 2>/dev/null; echo "exit $?"; expect "the old file is whole" 'cmp -s old .env'
left=$(ls -A | grep -E '^\.env\..{6}$'); echo "left behind: $(echo "$left" | wc -w) temporary file"
expect "git ignores it" 'git -C "$OLDPWD" check-ignore -q "MotorcycleRental/$left"'
bash init-env.sh; expect "running it again completes" '[ "$(grep -cE "^TEST_ADMIN_PASSWORD=[0-9a-f]{48}$" .env)" = 1 ]'
[ $failed = 0 ] && echo "ALL PASS"; exit $failed
