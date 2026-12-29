// Check of ADR 0003 (#26): the realm settings put the role in the claim `roles` of the access token.
// Run: node docs/milestone-2/026-identity-provider/evidence/token-check/check.mjs
// One throwaway Keycloak container, removed at the end. Passwords are made up at each run and never
// printed; of a token only the decoded content is printed, never the signed text.
import { spawnSync } from 'node:child_process';
import { createHash, randomBytes } from 'node:crypto';
import { fileURLToPath } from 'node:url';
import { dirname } from 'node:path';

const IMAGE = 'quay.io/keycloak/keycloak:26.8.4';
const NAME = 'adr26-keycloak', NET = 'adr26-net', PORT = 18026;
const BASE = `http://127.0.0.1:${PORT}`, REALM = `${BASE}/realms/moto-rental`;
const here = dirname(fileURLToPath(import.meta.url));
const secret = () => 'Aa1' + randomBytes(12).toString('hex');
const env = { ...process.env, ADMIN_PASSWORD: secret(), DRIVER_PASSWORD: secret(), KC_BOOTSTRAP_ADMIN_USERNAME: 'check', KC_BOOTSTRAP_ADMIN_PASSWORD: secret() };

const docker = (...args) => spawnSync('docker', args, { env, encoding: 'utf8' });
const must = (...args) => { const r = docker(...args); if (r.status !== 0) throw new Error(`docker ${args[0]}: ${r.stderr.trim()}`); return r.stdout.trim(); };
const lines = (...args) => must(...args).split('\n').filter(Boolean);
const containers = () => lines('ps', '-a', '--format', '{{.ID}}');
const networks = () => lines('network', 'ls', '--format', '{{.ID}}');

let failed = 0;
const expect = (label, ok) => { console.log(`${ok ? 'PASS' : 'FAIL'} ${label}`); if (!ok) failed++; };
const content = (token) => JSON.parse(Buffer.from(token.split('.')[1], 'base64url'));
const show = (label, token) => { const c = content(token); console.log(`${label}:\n${JSON.stringify(c, null, 2)}`); return c; };
const same = (a, b) => JSON.stringify([a].flat().sort()) === JSON.stringify([b].flat().sort());

async function token(params) {
  const r = await fetch(`${REALM}/protocol/openid-connect/token`, { method: 'POST', body: new URLSearchParams(params) });
  const body = await r.json();
  if (!r.ok) throw new Error(`token ${r.status}: ${body.error} ${body.error_description}`);
  return body;
}
const byPassword = (username, password) => token({ grant_type: 'password', client_id: 'moto-rental-cli', username, password });

// A browser with no screen: keeps the cookies and follows redirects until a page or the callback.
const jar = new Map();
async function browse(url, form) {
  for (;;) {
    const r = await fetch(url, { redirect: 'manual', method: form ? 'POST' : 'GET', body: form && new URLSearchParams(form), headers: { cookie: [...jar].map(([k, v]) => `${k}=${v}`).join('; ') } });
    for (const c of r.headers.getSetCookie()) { const [pair] = c.split(';'); const i = pair.indexOf('='); jar.set(pair.slice(0, i), pair.slice(i + 1)); }
    const next = r.headers.get('location');
    if (!next) return { url, html: await r.text() };
    url = new URL(next, url).href; form = undefined;
    if (url.startsWith(`${BASE}/callback`)) return { url, html: '' };
  }
}
const unescape = (s) => s.replaceAll('&amp;', '&');
const action = (html) => { const m = html.match(/<form[^>]*\saction="([^"]+)"/); if (!m) throw new Error('no form in the page'); return unescape(m[1]); };

// Authorization code with PKCE, the flow of the front end. `steps` receives the first page.
async function byBrowser(extra, steps) {
  const verifier = randomBytes(32).toString('base64url');
  const query = new URLSearchParams({ client_id: 'moto-rental-web', redirect_uri: `${BASE}/callback`, response_type: 'code', scope: 'openid', code_challenge_method: 'S256', code_challenge: createHash('sha256').update(verifier).digest('base64url'), ...extra });
  const end = await steps(await browse(`${REALM}/protocol/openid-connect/auth?${query}`));
  const code = new URL(end.url).searchParams.get('code');
  if (!code) throw new Error('the flow ended with no code');
  return token({ grant_type: 'authorization_code', client_id: 'moto-rental-web', redirect_uri: `${BASE}/callback`, code, code_verifier: verifier });
}

let admin;
async function adminApi(method, path, body) {
  const login = await fetch(`${BASE}/realms/master/protocol/openid-connect/token`, { method: 'POST', body: new URLSearchParams({ grant_type: 'password', client_id: 'admin-cli', username: env.KC_BOOTSTRAP_ADMIN_USERNAME, password: env.KC_BOOTSTRAP_ADMIN_PASSWORD }) });
  admin = (await login.json()).access_token;
  const r = await fetch(`${BASE}/admin/realms/moto-rental${path}`, { method, headers: { authorization: `Bearer ${admin}`, 'content-type': 'application/json' }, body: body && JSON.stringify(body) });
  if (!r.ok) throw new Error(`admin ${method} ${path.split('?')[0]}: ${r.status}`);
  const text = await r.text();
  return text ? JSON.parse(text) : null;
}
const userOf = async (username) => (await adminApi('GET', `/users?exact=true&username=${encodeURIComponent(username)}`))[0];
const clientOf = async (id) => (await adminApi('GET', `/clients?clientId=${id}`))[0];

async function ready() {
  const end = Date.now() + 240_000;
  while (Date.now() < end) {
    try { if ((await fetch(`${REALM}/.well-known/openid-configuration`)).ok) return; } catch { /* not listening yet */ }
    if (must('inspect', '-f', '{{.State.Running}}', NAME) !== 'true') break;
    await new Promise((r) => setTimeout(r, 1000));
  }
  const log = docker('logs', '--tail', '30', NAME);
  throw new Error(`Keycloak did not become ready:\n${log.stdout}${log.stderr}`);
}

async function checks() {
  console.log('\n== K1: token of the administrator, a person of the file');
  const adminTokens = await byPassword('admin@example.test', env.ADMIN_PASSWORD);
  const k1 = show('access token', adminTokens.access_token);
  expect('K1 roles is a list with admin and nothing else', Array.isArray(k1.roles) && same(k1.roles, 'admin'));
  expect('K1 aud has moto-rental-api', [k1.aud].flat().includes('moto-rental-api'));
  console.log(`     account in aud: ${[k1.aud].flat().includes('account') ? 'yes' : 'no'}`);
  expect('K1 iss and sub are there', k1.iss === REALM && Boolean(k1.sub));
  expect('K1 exp less iat is 300', k1.exp - k1.iat === 300);

  console.log('\n== K2: a person creates an account in the registration form');
  const person = { username: 'new.person@example.test', password: secret() };
  const signUp = await byBrowser({}, async (login) => {
    const link = login.html.match(/href="([^"]*login-actions\/registration[^"]*)"/);
    if (!link) throw new Error('the login page has no registration link');
    const form = await browse(new URL(unescape(link[1]), login.url).href);
    return browse(action(form.html), { username: person.username, email: person.username, firstName: 'New', lastName: 'Person', password: person.password, 'password-confirm': person.password });
  });
  const k2 = show('access token', signUp.access_token);
  expect('K2 roles is a list with driver and nothing else', Array.isArray(k2.roles) && same(k2.roles, 'driver'));

  console.log('\n== K3: that person changes their profile and adds a field named roles');
  let status;
  const after = await byBrowser({ kc_action: 'UPDATE_PROFILE' }, async (page) => {
    const end = await browse(action(page.html), { username: person.username, email: person.username, firstName: 'Changed', lastName: 'Person', roles: 'admin', 'user.attributes.roles': 'admin' });
    status = new URL(end.url).searchParams.get('kc_action_status');
    return end;
  });
  const stored = await userOf(person.username);
  console.log(`     answer of the form: ${status}; stored: ${JSON.stringify({ firstName: stored.firstName, attributes: stored.attributes ?? null })}`);
  expect('K3 the change of the profile was saved', stored.firstName === 'Changed');
  expect('K3 no field roles was stored', !stored.attributes?.roles);
  expect('K3 the next token has the same roles', same(content(after.access_token).roles, 'driver'));

  console.log('\n== K5a: no role mapper, looked at with the driver of the file');
  const cli = await clientOf('moto-rental-cli');
  const mapper = cli.protocolMappers.find((m) => m.name === 'roles');
  await adminApi('DELETE', `/clients/${cli.id}/protocol-mappers/models/${mapper.id}`);
  const none = show('access token', (await byPassword('driver@example.test', env.DRIVER_PASSWORD)).access_token);
  expect('K5a no roles at the top level', none.roles === undefined);
  expect('K5a the role is inside realm_access', none.realm_access?.roles.includes('driver') === true);

  console.log('\n== K5b: with the mapper and fullScopeAllowed on, the person of K2');
  const { id, ...again } = mapper;
  await adminApi('POST', `/clients/${cli.id}/protocol-mappers/models`, again);
  const withMapper = await clientOf('moto-rental-cli');
  await adminApi('PUT', `/clients/${cli.id}`, { ...withMapper, fullScopeAllowed: true });
  const full = show('access token', (await byPassword(person.username, person.password)).access_token);
  expect('K5b roles holds more than driver', Array.isArray(full.roles) && full.roles.includes('driver') && full.roles.length > 1);
  await adminApi('PUT', `/clients/${cli.id}`, { ...withMapper, fullScopeAllowed: false });

  console.log('\n== K4: the role is taken from a person and the token is renewed');
  const user = await userOf('admin@example.test');
  const role = await adminApi('GET', '/roles/admin');
  const before = await byPassword('admin@example.test', env.ADMIN_PASSWORD);
  await adminApi('DELETE', `/users/${user.id}/role-mappings/realm`, [role]);
  const renewed = await token({ grant_type: 'refresh_token', client_id: 'moto-rental-cli', refresh_token: before.refresh_token });
  const old = content(before.access_token), fresh = show('renewed access token', renewed.access_token);
  console.log(`     old token: roles ${JSON.stringify(old.roles)}, ${old.exp - Math.floor(Date.now() / 1000)} s left until exp`);
  expect('K4 the renewed token has no admin', ![fresh.roles ?? []].flat().includes('admin'));
  expect('K4 the old token still says admin until exp', same(old.roles, 'admin') && old.exp * 1000 > Date.now());

  console.log('\n== K7: what the file gives a person written in it (realm probe, probe-realm.json)');
  // fullScopeAllowed is left on here, so that every role the person has would show.
  const probe = async (username) => {
    const r = await fetch(`${BASE}/realms/probe/protocol/openid-connect/token`, { method: 'POST', body: new URLSearchParams({ grant_type: 'password', client_id: 'probe-cli', username, password: env.DRIVER_PASSWORD }) });
    return { status: r.status, body: await r.json() };
  };
  const noRoles = content((await probe('no-roles@example.test')).body.access_token);
  console.log(`     person with no realmRoles: roles ${JSON.stringify(noRoles.roles ?? null)}`);
  expect('K7 a person with no realmRoles has no role, not even the default ones', (noRoles.roles ?? []).length === 0);
  const typo = content((await probe('typo@example.test')).body.access_token);
  console.log(`     person with the role "drivr": roles ${JSON.stringify(typo.roles ?? null)}`);
  expect('K7 a role typed wrong is created and reaches the token', same(typo.roles ?? [], 'drivr'));
  const noNames = await probe('no-names');
  console.log(`     person with no e-mail and no names: ${noNames.status} ${noNames.body.error}: ${noNames.body.error_description}`);
  expect('K7 the password grant refuses a person with no e-mail and no names', noNames.body.error === 'invalid_grant' && noNames.body.error_description === 'Account is not fully set up');
}

if (lines('ps', '-a', '--format', '{{.Names}}').includes(NAME) || lines('network', 'ls', '--format', '{{.Name}}').includes(NET)) {
  console.error(`${NAME} or ${NET} already exists; nothing was touched`);
  process.exit(1);
}
const containersBefore = containers(), networksBefore = networks();
let madeNet = false, madeContainer = false;
const started = Date.now();
try {
  must('network', 'create', NET); madeNet = true;
  // The folder of this script is read-only at the place of the import; only the .json of it is read.
  must('create', '--name', NAME, '--network', NET, '-p', `127.0.0.1:${PORT}:8080`, '--cpus', '1', '--memory', '1g',
    '--mount', `type=bind,source=${here},target=/opt/keycloak/data/import,readonly`,
    '-e', 'ADMIN_PASSWORD', '-e', 'DRIVER_PASSWORD', '-e', 'KC_BOOTSTRAP_ADMIN_USERNAME', '-e', 'KC_BOOTSTRAP_ADMIN_PASSWORD',
    IMAGE, 'start-dev', '--import-realm');
  madeContainer = true;
  must('start', NAME);
  await ready();
  console.log(`Keycloak ${IMAGE.split(':')[1]} ready after ${Math.round((Date.now() - started) / 1000)} s`);
  await checks();
} catch (e) {
  console.log(`FAIL ${e.message}`); failed++;
} finally {
  console.log('\n== K6: clean up');
  if (madeContainer) docker('rm', '-f', '-v', NAME);
  if (madeNet) docker('network', 'rm', NET);
  const left = lines('ps', '-a', '--format', '{{.Names}}').includes(NAME) || lines('network', 'ls', '--format', '{{.Name}}').includes(NET);
  expect('K6 no container and no network of the check is left', !left);
  const now = containers(), nets = networks();
  expect(`K6 the ${containersBefore.length} containers and ${networksBefore.length} networks of others that were there are still there`, containersBefore.every((i) => now.includes(i)) && networksBefore.every((i) => nets.includes(i)));
  console.log(`\n${failed} failed, ${Math.round((Date.now() - started) / 1000)} s`);
  process.exitCode = failed ? 1 : 0;
}
