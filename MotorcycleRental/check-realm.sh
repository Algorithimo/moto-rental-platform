#!/usr/bin/env bash
# Fails when the realm file of the local identity provider holds a mistake that Keycloak accepts in silence (issue #27):
# a password in the file, a variable the container does not receive, a role nobody declared, more than "driver" for who
# signs up, a role "driver" that holds others, or a client that may do too much. It needs Node and the ".env" file of this folder ("bash init-env.sh").
# Usage: bash MotorcycleRental/check-realm.sh
set -euo pipefail
cd "$(dirname "$0")"

docker compose config --format json | node -e '
  const fs = require("fs");
  const received = JSON.parse(fs.readFileSync(0, "utf8")).services.keycloak.environment;
  const text = fs.readFileSync("keycloak/import/moto-rental-realm.json", "utf8");
  const realm = JSON.parse(text);
  const roles = realm.roles?.realm ?? [], users = realm.users ?? [], clients = realm.clients ?? [];
  const problems = [];
  const refuse = (when, why) => { if (when) problems.push(why); };

  for (const u of users)
    for (const c of u.credentials ?? [])
      refuse(!/^\$\{\w+\}$/.test(c.value), `the password of ${u.username} is not exactly \${NAME}: a value or a default would be versioned`);
  for (const c of clients)
    refuse("secret" in c, `the client ${c.clientId} has a secret in the file`);

  for (const [, name] of text.matchAll(/\$\{([^}]*)\}/g))
    refuse(!Object.hasOwn(received, name), `the service keycloak does not receive "${name}": Keycloak could keep the text \${${name}} as the value`);

  for (const u of users)
    for (const r of u.realmRoles ?? [])
      refuse(!roles.some(d => d.name === r), `the role "${r}" of ${u.username} is not declared: Keycloak would create it`);

  const byDefault = roles.find(r => r.name === realm.defaultRole?.name)?.composites;
  refuse(JSON.stringify(byDefault) !== JSON.stringify({ realm: ["driver"] }), "the default role does not hold exactly the role driver: it is what a person who signs up gets");

  refuse(roles.find(r => r.name === "driver")?.composites, "the role driver holds other roles: every person who signs up would have them");

  for (const c of clients) {
    refuse(c.fullScopeAllowed !== false, `the client ${c.clientId} does not have fullScopeAllowed off: its tokens would hold every role`);
    refuse(c.clientId !== "moto-rental-cli" && c.directAccessGrantsEnabled !== false, `the client ${c.clientId} does not have the password grant off (directAccessGrantsEnabled)`);
  }
  refuse(realm.attributes?.frontendUrl !== undefined, "the realm has frontendUrl: it would replace KC_HOSTNAME and change the issuer");

  for (const p of problems) console.log(`FAIL: ${p}`);
  if (problems.length) process.exit(1);
  console.log(`ok: the realm file has ${users.length} test people, no password and only declared roles`);
'
