// B1 to B12 of the plan of #32: a person signs in and out in a real browser, against the disposable copy of the stack.
// No package: Node, its WebSocket and an installed Edge (or the program of BROWSER). It takes about ten minutes, because tokens have to end.
//   folder=$(bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh make)
//   node docs/milestone-2/032-angular-login/evidence/browser.mjs "$(cygpath -m "$folder")" [folder of the screenshots]
//   the same with "b12" at the end runs B12 alone: "npm start" and the API by the SDK, of this checkout, on 4200 and 5067
//   and with "review" the checks of the review alone: the addresses that say a session is over, and the hint of the sign-out
//   bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh remove "$folder"
// It writes the ".env" of the copy, with passwords made here at random; it reads none and prints none.
// The browser and the copy are docs/tools/local-browser.mjs since #33, which the checks of the next screens use too.
import { execFileSync, spawn, spawnSync } from 'node:child_process';
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';

import { API, PAGE, PROVIDER, REALM, bash, check, localCopy, openBrowser, until } from '../../../tools/local-browser.mjs';

const [copy, pictures, part] = process.argv.slice(2);
if (!copy) throw new Error('usage: node browser.mjs <folder of the copy> [folder of the screenshots]');
const { stack, secret, run, admin, provider, start } = localCopy(copy);
const browser = await openBrowser();
browser.knows(secret);
const { person } = browser;

// The administrator sees the fleet, empty here, since #33: the read is asked again by "Search". The driver, never
// registered here, lands on the sign-up since #35
const FIRST = { admin: 'No motorcycle registered yet', driver: 'Only A or AB can rent' };
class Tab extends browser.Tab {
  async signIn(who) { await super.signIn(who); await this.shows(FIRST[who]); }
  /** Presses "Search" in the fleet and gives the first answer: the page may still show the one of before. */
  async asks() { this.calls.length = 0; await this.press('Search'); return until('an answer of the API', async () => this.calls.find((call) => call.includes(' /api/'))); }
  async picture(name) { if (pictures) await this.savePicture(join(pictures, `32-${name}.png`)); }
}

async function role(what, name) {
  const [user] = await admin('/users?username=admin@example.test&exact=true');
  await admin(`/users/${user.id}/role-mappings/realm`, { method: what, body: JSON.stringify([await admin(`/roles/${name}`)]) });
}

// ---- The checks ----

const READ = { admin: 'GET /api/admin/motorcycles', driver: 'GET /api/motorcycles/available' };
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
    await r.go('/notifications'); await r.shows('No notification yet'); await r.go(url); await sleep(3000);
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
  check('the menu of UT-105, with the name of the ID token, and the API answers', (await a.text()) === 'Test Administrator Sign out Motorcycles Notifications Motorcycles Register a motorcycle Part of the plate Search No motorcycle registered yet', await a.text());
  check('the first screen of the role', (await a.url()) === '/motorcycles', await a.url());
  const kept = await a.stored();

  console.log('\nB3. What the browser keeps after the sign-in');
  check('the mark alone, no token', kept === '{"local":{},"session":{"signed-in":"yes"}}', kept);
  check('the address of the callback is not in the history', !(await a.send('Page.getNavigationHistory')).entries.some(({ url }) => url.includes('/signin/callback')));

  console.log('\nB4. Reload /notifications');
  await a.press('Notifications'); await a.shows('No notification yet');
  const before = (await a.send('Page.getNavigationHistory')).entries.length;
  await a.send('Page.reload'); await sleep(500); await a.shows('No notification yet');
  check('the same page, signed in, with nothing typed', (await a.url()) === '/notifications' && (await a.text()).startsWith('Test Administrator'), await a.url());
  const after = (await a.send('Page.getNavigationHistory')).entries;
  check('no page is added to the history', after.length === before, { before, after: after.map(({ url }) => url.split('?')[0]) });

  console.log('\nB1 and B2. A page of the other role');
  await a.go('/rent'); await a.shows('may not open this page'); await a.picture('ut-007-forbidden');
  check('the administrator at /rent: UT-007, with no menu', (await a.text()) === 'Rent a motorcycle by the day Your account may not open this page Sign in with an account that may open it. Sign in with another account', await a.url());
  await d.signIn('driver'); await d.picture('ut-106-driver');
  const form = await d.text();
  check('the menu of UT-106, and the sign-up form of who is not registered', (await d.url()) === '/registration/sign-up' && form.startsWith('Test Driver Sign out Rent My rentals My registration Sign up as a driver Two steps') && form.endsWith('Sign up'), form);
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
  await a.signIn('admin').catch(async () => { await a.go('/motorcycles'); await a.shows(FIRST.admin); });
  a.calls.length = 0;
  await sleep(331_000);
  await a.press('Search'); await until('the repeated request', async () => a.calls.filter((call) => call.startsWith(READ.admin)).length === 2);
  await a.shows(FIRST.admin);
  check('401, one call to the token endpoint, 200', JSON.stringify(a.calls.filter((call) => !call.includes('.well-known'))) === JSON.stringify([`${READ.admin} 401`, 'POST /protocol/openid-connect/token 200', `${READ.admin} 200`]), a.calls);

  // From here a token lasts 20 seconds, to wait less: it is refused 30 seconds after its end, as the one of five minutes.
  await admin('', { method: 'PUT', body: JSON.stringify({ accessTokenLifespan: 20 }) });
  const ended = () => sleep(52_000);

  console.log('\nB6. Sign out in a second tab');
  const first = await Tab.open(one), second = await Tab.open(one);
  await first.go('/'); await first.press('Sign in'); await first.shows(FIRST.admin);
  await second.go('/'); await second.press('Sign in'); await second.shows(FIRST.admin);
  check('the second tab signs in with nothing typed', (await second.text()).startsWith('Test Administrator'));
  await second.press('Sign out'); await until('the way back from the provider', async () => (await second.url()) === '/signed-out' && (await second.stored()) === '{"local":{},"session":{}}'); await sleep(1000);
  await second.shows('You signed out'); await second.picture('ut-008-signed-out');
  check('the second says "You signed out", and nothing more', (await second.text()) === 'Rent a motorcycle by the day You signed out Sign in again', await second.text());
  await second.press('Sign in again');
  check('"Sign in again" asks for the password', await until('the page of the provider', () => second.run('Boolean(document.querySelector("#password"))')));
  await ended();
  await first.press('Search'); await first.shows('Your session ended'); await first.picture('ut-006-ended');
  check('the first, after the end of its token: UT-006', (await first.text()) === 'Rent a motorcycle by the day Your session ended. Sign in again Sign in', await first.text());

  console.log('\nB6. Somebody else signs in in the second tab');
  await first.signIn('admin');
  await second.go('/'); await second.press('Sign in'); await second.shows(FIRST.admin); await second.press('Sign out'); await sleep(1500); await second.shows('You signed out');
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
  await a.press('Search'); await a.shows('may not open this page');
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
  await a.press('Search'); await a.shows('Sign-in is unavailable now');
  // since PA-119 (#33) the person whose token was refused is put out here, and is told so
  check('after the end of the token: UT-005 (FT-010), signed out with its two sentences', (await a.url()) === '/signin/unavailable'
    && (await a.text()) === 'Rent a motorcycle by the day Sign-in is unavailable now. Try again later You were signed out The sign-in service did not answer, so your session there may still be open. On a shared computer, close the browser Try again', await a.text());
  check('nothing is left in the browser', (await a.stored()) === '{"local":{},"session":{}}', await a.stored());
  await provider.start();
  await d.press('Try again'); await d.type('driver'); await d.shows('Test Driver');
  check('started again, "Try again" signs in', true, await d.url());

  console.log('\nB10. The console of every tab, in every step');
  browser.checkConsole();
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

let stopped;
try { if (part === 'b12') await b12(); else if (part === 'review') { start('api', 'keycloak', 'web'); await review(); } else { await checks(); await b11(); } } catch (error) { stopped = error; }
process.exit(await browser.close(stopped));
