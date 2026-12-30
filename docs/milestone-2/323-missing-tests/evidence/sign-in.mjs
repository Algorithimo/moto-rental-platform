// What of the sign-in happens at the identity provider (FT-006, FT-009, FT-010), against the copy of the stack made by
// docs/milestone-2/027-local-identity-provider/evidence/local-copy.sh and already up. No token, code, cookie or password is printed.
//   node --env-file=<folder of the copy>/MotorcycleRental/.env sign-in.mjs <folder of the copy> wrong-password|role-taken|provider-stopped [--broken]
// --broken leaves out the step that the case is about, to see the script end with an error.
// Exit code 1 with what was expected and what came, on any other result. The role and the provider are left as they were found.
import { execFileSync } from 'node:child_process';
import { createHash, randomBytes, randomInt } from 'node:crypto';
import { join } from 'node:path';

const [folder, name, flag] = process.argv.slice(2);
const broken = flag === '--broken';
const stack = join(folder ?? '', 'MotorcycleRental');
const idp = 'http://localhost:28180', realm = `${idp}/realms/moto-rental`, api = 'http://127.0.0.1:28080';
const web = { client_id: 'moto-rental-web', redirect_uri: 'http://localhost:4200/' };
const admin = 'admin@example.test';

const secret = (key) => {
  if (!process.env[key]) throw new Error(`${key} is not in the environment: use --env-file`);
  return process.env[key];
};
const compose = (...args) => execFileSync('docker', ['compose', '-p', 'i27', ...args],
  { cwd: stack, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'], timeout: 300_000 }).trim();
const ask = (url, options) => fetch(url, { redirect: 'manual', signal: AbortSignal.timeout(20_000), ...options });
function expect(what, came, expected) {
  const [a, b] = [came, expected].map((value) => JSON.stringify(value));
  if (a !== b) throw new Error(`${what}: expected ${b}, came ${a}`);
  console.log(`ok  ${what}: ${a}`);
}

// ---- the page of the provider, opened as the front end does ----
class Browser {
  #jar = new Map();
  #verifier = randomBytes(32).toString('base64url');

  async #go(url, form) {
    for (;;) {
      const answer = await ask(url, { method: form ? 'POST' : 'GET', body: form && new URLSearchParams(form),
        headers: { cookie: [...this.#jar].map((c) => c.join('=')).join('; ') } });
      for (const cookie of answer.headers.getSetCookie()) { const [, k, v] = /^([^=]*)=([^;]*)/.exec(cookie); this.#jar.set(k, v); }
      const next = answer.headers.get('location');
      if (!next) { this.html = await answer.text(); return null; }
      url = new URL(next, url).href; form = undefined;
      if (url.startsWith(web.redirect_uri)) return new URL(url).searchParams.get('code');
    }
  }

  open() {
    return this.#go(`${realm}/protocol/openid-connect/auth?${new URLSearchParams({ ...web, response_type: 'code', scope: 'openid',
      code_challenge_method: 'S256', code_challenge: createHash('sha256').update(this.#verifier).digest('base64url') })}`);
  }

  /** Types the password in the page that is open. Answers the code, or null when the page is still the one of the sign-in. */
  type(username, password) {
    const action = /<form[^>]*\saction="([^"]*login-actions\/authenticate[^"]*)"/.exec(this.html);
    if (!action) throw new Error('the page has no form to sign in');
    return this.#go(action[1].replaceAll('&amp;', '&'), { username, password });
  }

  get message() { return /id="input-error-username"[^>]*>\s*(?:<[^>]*>\s*)*([^<]*?)\s*</.exec(this.html)?.[1] ?? null; }

  tokens(code) { return grant({ grant_type: 'authorization_code', ...web, code, code_verifier: this.#verifier }); }
}
async function grant(form, of = realm) {
  const answer = await ask(`${of}/protocol/openid-connect/token`, { method: 'POST', body: new URLSearchParams(form) });
  const body = await answer.json();
  return answer.ok ? body : null;
}
const renew = (tokens) => grant({ grant_type: 'refresh_token', client_id: web.client_id, refresh_token: tokens.refresh_token });
async function signIn() {
  const browser = new Browser();
  await browser.open();
  const code = await browser.type(admin, secret('TEST_ADMIN_PASSWORD'));
  return code && browser.tokens(code);
}
const roles = (tokens) => JSON.parse(Buffer.from(tokens.access_token.split('.')[1], 'base64url')).roles ?? [];
/** For a provider already seen stopped, "no answer" is a connection refused or cut: a time that ended is an error of the check. */
const orNoAnswer = (work) => work().then((tokens) => (tokens ? 'a token' : 'no token'), (error) => {
  if (error.message !== 'fetch failed') throw error;
  return 'no answer';
});

// ---- the API ----
const letters = (n) => Array.from({ length: n }, () => String.fromCharCode(65 + randomInt(26))).join('');
const newPlate = () => `${letters(3)}${randomInt(10)}${letters(1)}${randomInt(10, 100)}`;
const register = async (tokens, plate) => (await ask(`${api}/api/admin/motorcycles`, { method: 'POST',
  headers: { authorization: `Bearer ${tokens.access_token}`, 'content-type': 'application/json' },
  body: JSON.stringify({ identifier: 'CHECK', year: 2023, model: 'Check', plate }) })).status;
async function stored(tokens, plate) {
  const answer = await ask(`${api}/api/admin/motorcycles?plate=${plate}`, { headers: { authorization: `Bearer ${tokens.access_token}` } });
  if (!answer.ok) throw new Error(`the list of the motorcycles answered ${answer.status}`);
  return (await answer.json()).data.total;
}

// ---- the administration of the provider ----
async function roleOfTheAdministrator(method) {
  const console_ = await grant({ grant_type: 'password', client_id: 'admin-cli', username: 'admin', password: secret('KEYCLOAK_ADMIN_PASSWORD') }, `${idp}/realms/master`);
  if (!console_) throw new Error('the administrator of the provider did not sign in');
  const headers = { authorization: `Bearer ${console_.access_token}`, 'content-type': 'application/json' };
  const call = async (path, options) => {
    const answer = await ask(`${idp}/admin/realms/moto-rental/${path}`, { headers, ...options });
    if (!answer.ok) throw new Error(`the administration of the provider answered ${answer.status} to ${options?.method ?? 'GET'}`);
    return answer.status === 204 ? null : answer.json();
  };
  const [person] = await call(`users?exact=true&username=${encodeURIComponent(admin)}`);
  const mappings = `users/${person.id}/role-mappings/realm`;
  if (method) await call(mappings, { method, body: JSON.stringify([await call('roles/admin')]) });
  return (await call(mappings)).some((role) => role.name === 'admin');
}

const cases = {
  async 'wrong-password'() {
    const browser = new Browser();
    await browser.open();
    const code = await browser.type(admin, broken ? secret('TEST_ADMIN_PASSWORD') : 'not-the-password');
    expect('a wrong password typed: a code came back', code !== null, false);
    expect('the page is still the one of the sign-in, and says', browser.message, 'Invalid username or password.');
    const right = await browser.type(admin, secret('TEST_ADMIN_PASSWORD'));
    expect('the right password typed in the same page: a code came back', right !== null, true);
    expect('the roles of its token', roles(await browser.tokens(right)), ['admin']);
  },

  async 'role-taken'() {
    expect('the test administrator has the role at the start', await roleOfTheAdministrator(), true);
    restore = async () => { if (!await roleOfTheAdministrator('POST')) throw new Error('the role was not given back'); };
    const [m1, m2] = [newPlate(), newPlate()];
    const before = await signIn();
    expect('the roles of the token in hand', roles(before), ['admin']);
    if (!broken) expect('the role taken away at the provider: they still have it', await roleOfTheAdministrator('DELETE'), false);
    expect('M1 with the token in hand', await register(before, m1), 201);
    const after = await renew(before);
    expect('the roles of the renewed token', after && roles(after), []);
    expect('M2 with the renewed token', await register(after, m2), 403);
    expect('the role given back: they have it', await roleOfTheAdministrator('POST'), true);
    const again = await signIn();
    expect('M1 and M2 in the list', [await stored(again, m1), await stored(again, m2)], [1, 0]);
  },

  async 'provider-stopped'() {
    const state = () => compose('ps', '-a', '--format', '{{.State}}', 'keycloak');
    expect('the provider at the start', state(), 'running');
    restore = async () => { compose('up', '-d', '--wait', 'keycloak'); };
    const plate = newPlate();
    const before = await signIn();
    expect('the roles of the token in hand', roles(before), ['admin']);
    if (!broken) compose('stop', 'keycloak');
    expect('the provider', state(), 'exited');
    expect('a sign-in', await orNoAnswer(signIn), 'no answer');
    expect('a renewal', await orNoAnswer(() => renew(before)), 'no answer');
    compose('restart', 'api');
    for (let tries = 0; (await ask(`${api}/health`).catch(() => null))?.status !== 200; tries += 1) {
      if (tries === 60) throw new Error('the API did not come back in one minute');
      await new Promise((done) => setTimeout(done, 1000));
    }
    const start = Date.now();
    expect('the API, restarted and with no key, asked to register a motorcycle', await register(before, plate), 500);
    expect('answered within 15 seconds', Date.now() - start < 15_000, true);
    await restore();
    expect('the provider, started again', state(), 'running');
    const renewed = await renew(before);
    expect('a renewal of the session of before gives a token', renewed !== null, true);
    const again = await signIn();
    expect('a sign-in gives a token', again !== null, true);
    expect('the motorcycle in the list', await stored(again, plate), 0);
    expect('the same motorcycle registered now', await register(again, plate), 201);
  },
};

let restore = async () => {};
let ending;
/** Once, whoever asks first: the end of the case or an interruption. */
const end = (code) => ending ??= restore().then(() => code, (error) => {
  console.error(`NOT LEFT AS IT WAS FOUND: ${error.message}. "local-copy.sh remove" erases the copy`);
  return 1;
}).then((last) => { console.log(`[exit ${last}]`); process.exit(last); });

if (!cases[name] || (flag && !broken)) {
  console.error('usage: node --env-file=<copy>/MotorcycleRental/.env sign-in.mjs <folder of the copy> wrong-password|role-taken|provider-stopped [--broken]');
  process.exit(2);
}
for (const signal of ['SIGINT', 'SIGTERM', 'SIGBREAK']) process.on(signal, () => { console.error('interrupted'); end(1); });
console.log(`$ node sign-in.mjs <copy> ${name}${broken ? ' --broken' : ''}`);
cases[name]().then(() => end(0), (error) => {
  console.error(`FAILED ${error.message.replaceAll(folder, '<copy>')}`);
  end(1);
});
