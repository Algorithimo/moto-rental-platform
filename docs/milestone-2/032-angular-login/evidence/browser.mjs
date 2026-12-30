// B1 to B12 of the plan of #32: a person signs in and out in a real browser, against the disposable copy of the stack.
// No package: Node, its WebSocket and an installed Edge (or the program of BROWSER). It takes about ten minutes, because tokens have to end.
//   folder=$(bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh make)
//   node docs/milestone-2/032-angular-login/evidence/browser.mjs "$(cygpath -m "$folder")" [folder of the screenshots]
//   the same with "b12" at the end runs B12 alone: "npm start" and the API by the SDK, of this checkout, on 4200 and 5067
//   and with "review" the checks of the review alone: the addresses that say a session is over, and the hint of the sign-out
//   bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh remove "$folder"
// It writes the ".env" of the copy, with passwords made here at random; it reads none and prints none.
import { execFileSync, spawn, spawnSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';

const [copy, pictures, part] = process.argv.slice(2);
if (!copy) throw new Error('usage: node browser.mjs <folder of the copy> [folder of the screenshots]');
const stack = join(copy, 'MotorcycleRental');
const PAGE = 'http://localhost:4200';
const API = ['http://localhost:8080', 'http://localhost:5067']; // of the copy, and of the SDK
const PROVIDER = 'http://localhost:8180';
const REALM = `${PROVIDER}/realms/moto-rental`;
const secret = { admin: randomBytes(24).toString('hex'), driver: randomBytes(24).toString('hex'), console: randomBytes(24).toString('hex'), database: randomBytes(24).toString('hex') };
const run = (program, args) => execFileSync(program, args, { cwd: stack, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'] });
const bash = process.platform === 'win32' ? 'C:/Program Files/Git/bin/bash.exe' : 'bash';

let failures = 0;
const check = (what, passed, seen) => {
  if (!passed) failures += 1;
  console.log(`${passed ? 'ok  ' : 'FAIL'} ${what}${passed && seen === undefined ? '' : `: ${typeof seen === 'string' ? seen : JSON.stringify(seen)}`}`);
};
const until = async (what, ask, seconds = 20) => {
  for (const end = Date.now() + seconds * 1000; Date.now() < end; await sleep(100)) {
    const answer = await ask().catch(() => false);
    if (answer) return answer;
  }
  throw new Error(`waited ${seconds} s for: ${what}`);
};

// ---- The browser ----

const profile = mkdtempSync(join(tmpdir(), 'sign-in-check-'));
const browser = spawn(process.env.BROWSER ?? 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', ['--headless=new', '--remote-debugging-port=0',
  `--user-data-dir=${profile}`, '--no-first-run', '--no-default-browser-check', '--disable-extensions', '--disable-background-networking', '--window-size=900,500', 'about:blank'], { stdio: 'ignore' });
const port = await until('the browser', async () => { const lines = readFileSync(join(profile, 'DevToolsActivePort'), 'utf8').split('\n'); return lines[1] && lines; });
const socket = new WebSocket(`ws://127.0.0.1:${port[0]}${port[1]}`);
await new Promise((done, fail) => { socket.onopen = done; socket.onerror = fail; });
const waiting = new Map(), tabs = new Map();
let count = 0;
const send = (method, params = {}, sessionId) => new Promise((done, fail) => { waiting.set(count += 1, { done, fail }); socket.send(JSON.stringify({ id: count, method, params, sessionId })); });
socket.onmessage = ({ data }) => {
  const { id, result, error, method, params, sessionId } = JSON.parse(data);
  if (id) { const { done, fail } = waiting.get(id); waiting.delete(id); if (error) fail(new Error(error.message)); else done(result); return; }
  tabs.get(sessionId)?.heard(method, params);
};

const console_ = []; // what the console of every tab said, with the page it was said in
class Tab {
  calls = []; // the requests to the API and to the provider: "GET /api/... 200"
  static async open(context) {
    const { targetId } = await send('Target.createTarget', { url: 'about:blank', browserContextId: context });
    const { sessionId } = await send('Target.attachToTarget', { targetId, flatten: true });
    const tab = new Tab(); tab.id = sessionId; tabs.set(sessionId, tab);
    for (const domain of ['Page', 'Network', 'Runtime', 'Log']) await tab.send(`${domain}.enable`);
    return tab;
  }
  send(method, params) { return send(method, params, this.id); }
  heard(method, params) {
    if (method === 'Network.requestWillBeSent') this.asked = { ...this.asked, [params.requestId]: params.request.method };
    if (method === 'Network.requestWillBeSent') this.hint = new URL(params.request.url).searchParams.get('id_token_hint') ?? this.hint;
    if (method === 'Network.responseReceived' && params.type !== 'Preflight') {
      const { pathname, origin } = new URL(params.response.url);
      // the script that the antivirus of the machine adds to the page calls an address of its own
      if ([...API, PROVIDER].includes(origin) && ['XHR', 'Fetch'].includes(params.type)) this.calls.push(`${this.asked?.[params.requestId]} ${pathname.replace('/realms/moto-rental', '')} ${params.response.status}`);
    }
    if (method === 'Log.entryAdded') console_.push({ level: params.entry.level, text: params.entry.text, at: params.entry.url ?? '' });
    if (method === 'Runtime.exceptionThrown') console_.push({ level: 'exception', text: params.exceptionDetails.exception?.description?.split('\n')[0] ?? params.exceptionDetails.text, at: '' });
  }
  async run(code) {
    const { result, exceptionDetails } = await this.send('Runtime.evaluate', { expression: code, awaitPromise: true, returnByValue: true });
    if (exceptionDetails) throw new Error(exceptionDetails.exception?.description?.split('\n')[0] ?? exceptionDetails.text);
    return result.value;
  }
  go(url) { return this.send('Page.navigate', { url: url.startsWith('/') ? PAGE + url : url }); }
  url() { return this.run('location.href.split("?")[0]').then((url) => url.replace(PAGE, '')); }
  text() { return this.run('document.body.innerText.replace(/\\s+/g, " ").trim()'); }
  async shows(text, seconds) {
    let last;
    return until(`"${text}"`, async () => { last = await this.text(); return last.includes(text); }, seconds).catch((error) => { throw new Error(`${error.message}, and the page has: ${last}`); });
  }
  /** A click of the mouse, on what a person would press. */
  async press(label) {
    const at = await until(`the button "${label}"`, () => this.run(`(() => { const el = [...document.querySelectorAll('button, a, input[type=submit]')].find((e) => (e.innerText || e.value || '').trim() === ${JSON.stringify(label)} && !e.disabled); if (!el) return null; el.scrollIntoView(); const r = el.getBoundingClientRect(); return { x: r.x + r.width / 2, y: r.y + r.height / 2 }; })()`));
    for (const type of ['mousePressed', 'mouseReleased']) await this.send('Input.dispatchMouseEvent', { type, ...at, button: 'left', clickCount: 1 });
  }
  /** Types the account and the password in the page of the provider. */
  async type(person) {
    await until('the page of the provider', () => this.run('Boolean(document.querySelector("#password"))'));
    for (const [field, value] of [['#username', `${person}@example.test`], ['#password', secret[person]]]) {
      await this.run(`document.querySelector('${field}').focus()`);
      await this.send('Input.insertText', { text: value });
    }
    await this.send('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Enter', code: 'Enter', windowsVirtualKeyCode: 13, text: '\r' });
    await this.send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Enter', code: 'Enter', windowsVirtualKeyCode: 13 });
  }
  async signIn(person) { await this.go('/'); await this.press('Sign in'); await this.type(person); await this.shows('Sign out'); await this.shows('The API answered'); }
  /** Presses "Ask the API again" and gives the first answer: the page may still show the one of before. */
  async asks() { this.calls.length = 0; await this.press('Ask the API again'); return until('an answer of the API', async () => this.calls.find((call) => call.includes(' /api/'))); }
  async picture(name) {
    if (!pictures) return;
    const { data } = await this.send('Page.captureScreenshot', { format: 'png' });
    writeFileSync(join(pictures, `32-${name}.png`), Buffer.from(data, 'base64'));
  }
  /** Whether an address of the history of this tab has the ID token. */
  async hintInHistory() { return (await this.send('Page.getNavigationHistory')).entries.some(({ url }) => url.includes('id_token_hint')); }
  stored() { return this.run('JSON.stringify({ local: { ...localStorage }, session: { ...sessionStorage } })'); }
}
const person = async () => (await send('Target.createBrowserContext')).browserContextId; // cookies of its own, as another computer

// ---- The administration of the provider ----

const form = (fields) => ({ method: 'POST', body: new URLSearchParams(fields) });
async function admin(path, options = {}) {
  const { access_token: token } = await (await fetch(`${PROVIDER}/realms/master/protocol/openid-connect/token`, form({ grant_type: 'password', client_id: 'admin-cli', username: 'admin', password: secret.console }))).json();
  const answer = await fetch(`${PROVIDER}/admin/realms/moto-rental${path}`, { ...options, headers: { authorization: `Bearer ${token}`, 'content-type': 'application/json' } });
  if (!answer.ok) throw new Error(`the administration of the provider answered ${answer.status} to ${path}`);
  return answer.status === 200 ? answer.json() : null;
}
async function role(what, name) {
  const [user] = await admin('/users?username=admin@example.test&exact=true');
  await admin(`/users/${user.id}/role-mappings/realm`, { method: what, body: JSON.stringify([await admin(`/roles/${name}`)]) });
}
const provider = {
  stop: () => run('docker', ['stop', 'i28_keycloak']),
  start: async () => { run('docker', ['start', 'i28_keycloak']); await until('the provider', async () => (await fetch(`${REALM}/.well-known/openid-configuration`)).ok, 180); },
};

// ---- The checks ----

const READ = { admin: 'GET /api/admin/motorcycles', driver: 'GET /api/motorcycles/available' };
/** The copy with passwords of this run. What it had is erased: a password of before would stay in its database. */
function start(...services) {
  const env = join(stack, '.env');
  writeFileSync(env, `TEST_ADMIN_PASSWORD=${secret.admin}\nTEST_DRIVER_PASSWORD=${secret.driver}\nKEYCLOAK_ADMIN_PASSWORD=${secret.console}\nPOSTGRES_PASSWORD=${secret.database}\n`);
  run(bash, ['init-env.sh']);
  run('docker', ['compose', 'down', '--volumes']);
  run('docker', ['compose', 'up', '--detach', '--build', '--wait', ...services]);
}

/** What the review of #32 found: an address that speaks of a session is opened when the session is not as it says. */
async function review() {
  console.log('\nReview 1. /signin/forbidden in a new tab, with no session');
  const r = await Tab.open(await person());
  await r.go('/signin/forbidden'); await r.press('Sign in'); await r.type('admin'); await r.shows('Test Administrator').catch(() => undefined);
  check('the administrator lands on the first screen of the role', (await r.url()) === '/motorcycles', `${await r.url()}: ${await r.text()}`);

  console.log('\nReview 2. Sign out, sign in again, Back twice');
  await r.go('/'); await r.press('Sign out').catch(() => r.press('Sign in with another account'));
  await until('the way back from the provider', async () => r.hint && (await r.url()) === '/signed-out'); await sleep(1500);
  console.log(`     the ID token was in the address of the sign-out; it is in the history of the tab: ${await r.hintInHistory()}`);
  const status = (await fetch(`${API[0]}/api/admin/motorcycles`, { headers: { authorization: `Bearer ${r.hint}` } })).status;
  check('the API refuses that ID token as the token of a request', status === 401, status);
  await r.press('Sign in again'); await r.type('admin'); await r.shows('Test Administrator');
  for (const step of ['one', 'two']) { await r.run('history.back()'); await sleep(3000); console.log(`     Back, ${step}: ${(await r.url()).split('/').slice(0, 7).join('/')}: ${(await r.text()).slice(0, 90)}`); }
  check('no page says "You signed out"', (await r.text()).startsWith('Test Administrator') && (await r.url()) === '/motorcycles', await r.url());
  for (const url of ['/signed-out', '/signin/ended']) {
    await r.go('/notifications'); await r.shows('The API answered 200'); await r.go(url); await sleep(3000);
    check(`${url} typed with a session open leads to the first screen`, (await r.url()) === '/motorcycles' && (await r.text()).startsWith('Test Administrator'), `${await r.url()}: ${(await r.text()).slice(0, 60)}`);
  }
}

async function checks() {
  start('api', 'keycloak', 'web');

  const one = await person(), two = await person();
  const a = await Tab.open(one), d = await Tab.open(two);

  console.log('\nB1. The administrator');
  await a.go('/'); await a.shows('Sign in to choose'); await a.picture('ut-001-start');
  await a.signIn('admin'); await a.picture('ut-105-administrator');
  check('the menu of UT-105, with the name of the ID token, and the API answers', (await a.text()) === 'Test Administrator Sign out Motorcycles Notifications Motorcycles This screen is not built yet The API answered 200 Ask the API again', await a.text());
  check('the first screen of the role', (await a.url()) === '/motorcycles', await a.url());
  const kept = await a.stored();

  console.log('\nB3. What the browser keeps after the sign-in');
  check('the mark alone, no token', kept === '{"local":{},"session":{"signed-in":"yes"}}', kept);
  check('the address of the callback is not in the history', !(await a.send('Page.getNavigationHistory')).entries.some(({ url }) => url.includes('/signin/callback')));

  console.log('\nB4. Reload /notifications');
  await a.press('Notifications'); await a.shows('Notifications This screen');
  const before = (await a.send('Page.getNavigationHistory')).entries.length;
  await a.send('Page.reload'); await sleep(500); await a.shows('The API answered 200');
  check('the same page, signed in, with nothing typed', (await a.url()) === '/notifications' && (await a.text()).startsWith('Test Administrator'), await a.url());
  const after = (await a.send('Page.getNavigationHistory')).entries;
  check('no page is added to the history', after.length === before, { before, after: after.map(({ url }) => url.split('?')[0]) });

  console.log('\nB1 and B2. A page of the other role');
  await a.go('/rent'); await a.shows('may not open this page'); await a.picture('ut-007-forbidden');
  check('the administrator at /rent: UT-007, with no menu', (await a.text()) === 'Rent a motorcycle by the day Your account may not open this page Sign in with an account that may open it. Sign in with another account', await a.url());
  await d.signIn('driver'); await d.picture('ut-106-driver');
  check('the menu of UT-106, and the API answers', (await d.text()) === 'Test Driver Sign out Rent My rentals My registration My registration This screen is not built yet The API answered 200 Ask the API again', await d.text());
  await d.go('/motorcycles'); await d.shows('may not open this page');
  check('the driver at /motorcycles: UT-007, with no menu', !(await d.text()).includes('Sign out'), await d.url());
  await d.press('Sign in with another account'); await d.shows('You signed out');
  await d.press('Sign in again');
  check('"Sign in with another account" ends the session: the provider asks for the password', await until('the page of the provider', () => d.run('Boolean(document.querySelector("#password"))')));

  console.log('\nB9. "Sign in" and then Back');
  await d.go('/'); await d.press('Sign in'); await until('the page of the provider', () => d.run('Boolean(document.querySelector("#password"))'));
  await d.run('history.back()'); await d.shows('Sign in to choose');
  check('the button can be pressed', await d.run('!document.querySelector("button").disabled'));

  await review();

  console.log('\nB5. The token of five minutes ends (331 seconds)');
  await a.signIn('admin').catch(async () => { await a.go('/motorcycles'); await a.shows('The API answered 200'); });
  a.calls.length = 0;
  await sleep(331_000);
  await a.press('Ask the API again'); await until('the repeated request', async () => a.calls.filter((call) => call.startsWith(READ.admin)).length === 2);
  await a.shows('The API answered 200');
  check('401, one call to the token endpoint, 200', JSON.stringify(a.calls.filter((call) => !call.includes('.well-known'))) === JSON.stringify([`${READ.admin} 401`, 'POST /protocol/openid-connect/token 200', `${READ.admin} 200`]), a.calls);

  // From here a token lasts 20 seconds, to wait less: it is refused 30 seconds after its end, as the one of five minutes.
  await admin('', { method: 'PUT', body: JSON.stringify({ accessTokenLifespan: 20 }) });
  const ended = () => sleep(52_000);

  console.log('\nB6. Sign out in a second tab');
  const first = await Tab.open(one), second = await Tab.open(one);
  await first.go('/'); await first.press('Sign in'); await first.shows('The API answered 200');
  await second.go('/'); await second.press('Sign in'); await second.shows('The API answered 200');
  check('the second tab signs in with nothing typed', (await second.text()).startsWith('Test Administrator'));
  await second.press('Sign out'); await until('the way back from the provider', async () => (await second.url()) === '/signed-out' && (await second.stored()) === '{"local":{},"session":{}}'); await sleep(1000);
  await second.shows('You signed out'); await second.picture('ut-008-signed-out');
  check('the second says "You signed out", and nothing more', (await second.text()) === 'Rent a motorcycle by the day You signed out Sign in again', await second.text());
  await second.press('Sign in again');
  check('"Sign in again" asks for the password', await until('the page of the provider', () => second.run('Boolean(document.querySelector("#password"))')));
  await ended();
  await first.press('Ask the API again'); await first.shows('Your session ended'); await first.picture('ut-006-ended');
  check('the first, after the end of its token: UT-006', (await first.text()) === 'Rent a motorcycle by the day Your session ended. Sign in again Sign in', await first.text());

  console.log('\nB6. Somebody else signs in in the second tab');
  await first.signIn('admin');
  await second.go('/'); await second.press('Sign in'); await second.shows('The API answered 200'); await second.press('Sign out'); await sleep(1500); await second.shows('You signed out');
  await second.press('Sign in again'); await second.type('driver'); await second.shows('Test Driver');
  await first.press('Sign out');
  await until('the question of the provider', async () => (await first.url()).startsWith(PROVIDER));
  await until('the button of the question', () => first.run('Boolean(document.querySelector("#kc-logout"))'));
  console.log(`     the ID token is in the history of the tab at this page: ${await first.hintInHistory()}`);
  const question = await first.text(); await first.picture('b6-the-provider-asks');
  check('the page of the provider asks, and shows nothing of the administrator', /log ?out/i.test(question) && !question.includes('Administrator'), question);
  await first.run('document.querySelector("#kc-logout").click()'); await first.shows('You signed out');
  check('after the yes, back at /signed-out', (await first.url()) === '/signed-out', await first.url());
  await second.go('/registration'); await second.shows('Your session ended');
  check('and the session of the other person is over', true, await second.text());

  console.log('\nB7. The role is taken away');
  await a.go('/signin/ended'); await a.signIn('admin'); await role('DELETE', 'admin');
  check('the token of before still works', await a.asks() === `${READ.admin} 200`, a.calls);
  await ended(); a.calls.length = 0;
  await a.press('Ask the API again'); await a.shows('may not open this page');
  check('after its end: 401, renewal, 403 and UT-007', JSON.stringify(a.calls.filter((call) => !call.includes('.well-known'))) === JSON.stringify([`${READ.admin} 401`, 'POST /protocol/openid-connect/token 200', `${READ.admin} 403`]), a.calls);
  await role('POST', 'admin');
  await a.press('Sign in with another account'); await sleep(1500); await a.shows('You signed out');

  console.log('\nB8. The provider stops');
  const e = await Tab.open(await person()); await e.signIn('driver');
  await a.signIn('admin'); await d.go('/'); await d.shows('Sign in to choose');
  const wall = Date.now(); provider.stop();
  check('with a token still valid, the API answers (FT-005)', await a.asks() === `${READ.admin} 200`, `${a.calls}, ${Math.round((Date.now() - wall) / 1000)} s after the stop began`);
  await e.press('Sign out'); await e.shows('may still be open'); await e.picture('ut-008-provider-silent');
  check('"Sign out": UT-008 with the second sentence', (await e.text()) === 'Rent a motorcycle by the day You signed out The sign-in service did not answer, so your session there may still be open. On a shared computer, close the browser Sign in again', await e.text());
  await d.press('Sign in'); await d.shows('Sign-in is unavailable now'); await d.picture('ut-005-unavailable');
  check('"Sign in": UT-005', (await d.text()) === 'Rent a motorcycle by the day Sign-in is unavailable now. Try again later Try again', await d.text());
  await ended();
  await a.press('Ask the API again'); await a.shows('Sign-in is unavailable now');
  check('after the end of the token: UT-005 (FT-010)', (await a.url()) === '/signin/unavailable', a.calls.slice(-1));
  await provider.start();
  await d.press('Try again'); await d.type('driver'); await d.shows('Test Driver');
  check('started again, "Try again" signs in', true, await d.url());

  console.log('\nB10. The console of every tab, in every step');
  const mine = (text) => text.replace(/kaspersky-labs\.com\/[^'" ]*/g, 'kaspersky-labs.com/<id>');
  const policy = console_.filter(({ text }) => /Content Security Policy|violates/i.test(text)).map(({ text }) => mine(text));
  const others = policy.filter((text) => !text.includes('kaspersky-labs.com'));
  check('no violation of the policy but the ones of the antivirus of the machine', others.length === 0, { ofTheAntivirus: policy.length - others.length, others });
  const thrown = console_.filter(({ level }) => level === 'exception').map(({ text }) => mine(text));
  check('no error thrown in a page', thrown.length === 0, thrown);
  const headers = (await fetch(PAGE)).headers;
  console.log(`     the header, read with no browser: ${headers.get('content-security-policy')}`);
}

/** The service "web" with the setting absent, and with it empty. */
async function b11() {
  console.log('\nB11. "web" without the address of the provider');
  const file = join(stack, 'docker-compose.yml'), whole = readFileSync(file, 'utf8');
  for (const [what, line] of [['absent', ''], ['empty', '      OIDC_ISSUER: ""\n']]) {
    writeFileSync(file, whole.replace(/ {6}OIDC_ISSUER: .*\n/, line));
    let code = 0;
    try { run('docker', ['compose', 'up', '--detach', '--wait', '--force-recreate', 'web']); } catch (error) { code = error.status; }
    const said = execFileSync(bash, ['-c', 'docker logs i28_web 2>&1 | grep emerg | tail -1'], { encoding: 'utf8' }).trim().replace(/^.*\[emerg\]/, '[emerg]');
    const state = run('docker', ['inspect', '--format', '{{.State.Status}} {{if .State.Health}}{{.State.Health.Status}}{{end}}', 'i28_web']).trim();
    check(`${what}: "up --wait" ends with an error`, code !== 0, { code, state, said });
  }
  writeFileSync(file, whole);
}

/** The front end by the CLI and the API by the SDK, of this checkout, with the database and the provider of the copy. */
async function b12() {
  console.log('\nB12. "npm start" and the API run by the SDK');
  start('postgres', 'keycloak');
  const answers = async (url) => (await fetch(url)).ok;
  for (const url of [PAGE, 'http://127.0.0.1:5067/health']) if (await answers(url).catch(() => false)) throw new Error(`${url} answers already`);
  const settings = { ...process.env, ConnectionStrings__DefaultConnection: `Host=127.0.0.1;Port=25432;Database=motorcycle_rental_dev;Username=postgres;Password=${secret.database}` };
  const mine = [['dotnet run', 'MotorcycleRental/src/MotorcycleRental.Api'], ['npm start', 'web']].map(([line, folder]) => spawn(line, { shell: true, cwd: folder, env: settings, stdio: 'ignore' }));
  try {
    await until('the API', () => answers('http://127.0.0.1:5067/health'), 180);
    await until('the page', () => answers(PAGE), 180);
    const tab = await Tab.open(await person());
    await tab.signIn('admin'); await tab.picture('b12-npm-start');
    check('signed in, and the API answers', (await tab.text()).startsWith('Test Administrator') && tab.calls.includes(`${READ.admin} 200`), tab.calls);
  } finally {
    for (const { pid } of mine) if (process.platform === 'win32') spawnSync('taskkill', ['/pid', String(pid), '/t', '/f']); else process.kill(pid);
  }
}

try { if (part === 'b12') await b12(); else if (part === 'review') { start('api', 'keycloak', 'web'); await review(); } else { await checks(); await b11(); } } catch (error) { failures += 1; console.log(`FAIL stopped: ${error.message.split('\n')[0]}`); } finally {
  browser.kill(); await sleep(1000);
  try { rmSync(profile, { recursive: true, force: true }); } catch { /* the browser still holds a file */ }
}
console.log(failures ? `\n${failures} FAILED` : '\nALL PASSED');
process.exit(failures ? 1 : 0);
