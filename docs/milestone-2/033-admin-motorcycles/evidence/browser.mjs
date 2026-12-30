// C1 to C10 of the plan of #33, and C11, asked for in answer to PA-119: the fleet and the registration in a real browser, against the disposable copy of the stack.
//   folder=$(bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh make)
//   node docs/milestone-2/033-admin-motorcycles/evidence/browser.mjs "$(cygpath -m "$folder")" [pictures] [pictures of the prototype]
//   bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh remove "$folder"
// It takes about four minutes, three of them for tokens to end (C8 and C11). The copy gets a higher limit of requests: the 25
// motorcycles of C4 are stored in a few seconds, and the limit of a minute is not what these checks are about.
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { setTimeout as sleep } from 'node:timers/promises';

import { API, PAGE, check, localCopy, openBrowser, until } from '../../../tools/local-browser.mjs';

const [copy, pictures, ofPrototype] = process.argv.slice(2);
if (!copy) throw new Error('usage: node browser.mjs <folder of the copy> [folder of the pictures] [folder of the prototype ones]');
const { stack, secret, run, admin, provider, start, token } = localCopy(copy);
const browser = await openBrowser();
browser.knows(secret);
const WIDTHS = [1100, 390];
const FIELDS = ['identifier', 'year', 'model', 'plate'];
const PQR = { identifier: 'MOTO-2024', year: '2024', model: 'Model A', plate: 'PQR2S34' };
const LIST = 'GET /api/admin/motorcycles', REGISTER = 'POST /api/admin/motorcycles';

/** The whole page at the two widths, at twice the pixels, for a person to read. */
async function pictureOf(tab, folder, name) {
  if (!folder) return;
  mkdirSync(folder, { recursive: true });
  for (const width of WIDTHS) {
    const size = (height) => tab.send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 2, mobile: false });
    await size(500);
    await size(await tab.run('Math.max(500, document.documentElement.scrollHeight)'));
    await tab.savePicture(join(folder, `33-${name}-${width}.png`));
  }
  await tab.send('Emulation.clearDeviceMetricsOverride');
}

class Tab extends browser.Tab {
  /** Requests held by the browser, when asked: what to do with each is "onPaused". */
  heard(method, params) {
    if (method === 'Fetch.requestPaused') { if (params.request.method === 'OPTIONS') void this.send('Fetch.continueRequest', { requestId: params.requestId }); else this.onPaused(params); return; }
    super.heard(method, params);
  }
  async hold(requestStage, onPaused) { this.held = undefined; this.onPaused = onPaused; await this.send('Fetch.enable', { patterns: [{ urlPattern: `${API[0]}/api/admin/motorcycles*`, requestStage }] }); }
  release() { return this.send('Fetch.disable'); }
  picture(name) { return pictureOf(this, pictures, name); }
  /** Waits for the screen to be at rest: nothing is being loaded or sent. */
  settled(seconds) { return until('the screen at rest', () => this.run('!document.querySelector(".message.busy")'), seconds); }
  async value(id, value) {
    await this.run(`(() => { const input = document.querySelector('#${id}'); input.focus(); input.select(); })()`);
    if (value) await this.send('Input.insertText', { text: value }); else await this.run(`document.querySelector('#${id}').value = ''`);
  }
  async fill(typed) { for (const id of FIELDS) await this.value(id, typed[id]); }
  async toForm() { await this.press('Register a motorcycle'); await this.shows('ABC1234 or ABC1D23'); }
  async search(part) { await this.value('plate-search', part); await this.press('Search'); await sleep(200); await this.settled(); }
  plates() { return this.run('[...document.querySelectorAll("tbody .plate")].map((plate) => plate.textContent)'); }
  marked() { return this.run('[...document.querySelectorAll("tbody tr.new .plate")].map((plate) => plate.textContent)'); }
  pager() { return this.run('document.querySelector(".pager p")?.textContent.trim()'); }
  typed() { return this.run(`JSON.stringify(${JSON.stringify(FIELDS)}.map((id) => document.querySelector('#' + id).value))`).then(JSON.parse); }
  errors() { return this.run(`JSON.stringify([...document.querySelectorAll('.field .error')].map((p) => p.textContent.replace(/^! /, '').trim()))`).then(JSON.parse); }
  alert() { return this.run('document.querySelector("[role=alert] p")?.innerText.replace(/\\s+/g, " ").trim()'); }
  /** Tab, until the focus is on what has this text or id. */
  async tabTo(wanted) {
    for (let presses = 0; presses < 30; presses += 1) {
      if (await this.run(`[document.activeElement.id, document.activeElement.innerText?.trim()].includes(${JSON.stringify(wanted)})`)) return;
      await this.key('Tab');
    }
    throw new Error(`the keyboard does not reach "${wanted}"`);
  }
}

const sql = (query) => run('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'postgres', '-d', 'motorcycle_rental_dev', '-tAc', query]).trim();
const stored = (plate) => Number(sql(`select count(*) from "Motorcycles"${plate ? ` where "Plate" = '${plate}'` : ''}`));
/** A request straight to the API, with no browser. */
async function api(method, path, body) {
  const answer = await fetch(`${API[0]}/api/admin/motorcycles${path}`, { method, headers: { authorization: `Bearer ${await token('admin')}`, 'content-type': 'application/json' }, body: body && JSON.stringify(body) });
  return { status: answer.status, body: await answer.json() };
}
const signedIn = async (person) => { const tab = await Tab.open(await browser.person()); await tab.signIn(person); return tab; };

async function checks() {
  const file = join(stack, 'docker-compose.yml');
  const compose = readFileSync(file, 'utf8');
  if (!compose.includes('RateLimit__')) writeFileSync(file, compose.replace(/^( +)Swagger__Enabled: "true"$/m, '$&\n$1RateLimit__PermitsPerMinute: "1000"'));
  start('api', 'keycloak', 'web');

  console.log('\nC1. No motorcycle stored; PQR2S34 is registered with the keyboard alone');
  const a = await Tab.open(await browser.person());
  await a.hold('Request', (params) => { a.held = params; });
  await a.signIn('admin'); await a.shows('Loading the motorcycles'); await until('the read held', async () => a.held); await a.picture('fleet-loading');
  await a.send('Fetch.continueRequest', { requestId: a.held.requestId }); await a.release();
  await a.shows('No motorcycle registered yet');
  check('UT-013', stored() === 0, 'the screen says that none is registered, and the database has none');
  await a.picture('fleet-empty');
  await a.tabTo('Register a motorcycle'); await a.key('Enter'); await a.shows('ABC1234 or ABC1D23');
  check('UT-017', JSON.stringify(await a.typed()) === '["","","",""]', await a.text());
  await a.picture('new-form');
  for (const id of FIELDS) { await a.tabTo(id); await a.send('Input.insertText', { text: PQR[id] }); }
  a.calls.length = 0;
  await a.tabTo('Register'); await a.key('Enter');
  await a.shows('Motorcycle PQR2S34 registered'); await a.settled();
  check('UT-016: said, and its row marked', JSON.stringify(await a.marked()) === '["PQR2S34"]', { pager: await a.pager(), marked: await a.marked(), calls: a.calls });
  check('one row in the database (criterion 1)', stored('PQR2S34') === 1 && stored() === 1, `${stored('PQR2S34')} with the plate, ${stored()} in all`);

  console.log('\nC2. The same plate in small letters');
  await a.toForm(); await a.fill({ ...PQR, plate: 'pqr2s34' }); await a.press('Register'); await a.shows('Plate already exists');
  check('"Plate already exists", and one row (criterion 2)', stored() === 1, { alert: await a.alert(), rows: stored() });
  await a.picture('new-plate-exists');

  console.log('\nC3. The mistakes of UT-019, by the screen and straight to the API');
  await a.press('Cancel'); await a.settled(); await a.toForm();
  const wrong = { identifier: '', year: '2032', model: '', plate: 'PQR-234' };
  await a.fill(wrong); a.calls.length = 0; await a.press('Register'); await a.shows('Correct the 4 fields below. Nothing was registered');
  await sleep(1000);
  check('the screen sends nothing', !a.calls.some((call) => call.startsWith(REGISTER)), a.calls);
  await a.picture('new-fields');
  const ofScreen = await a.errors();
  const refused = await api('POST', '', { ...wrong, year: Number(wrong.year) });
  const ofApi = FIELDS.map((field) => refused.body.errors?.[field]?.[0]);
  check('the four sentences are the same, the year too (RK-72)', refused.status === 400 && JSON.stringify(ofScreen) === JSON.stringify(ofApi), { screen: ofScreen, api: ofApi, status: refused.status });

  console.log('\nC4. 25 more stored by the API: pages, search, and a registration on the second page');
  // digits and letters in the fifth place, to see that the database orders the plates as the screen compares them
  const plates = [...Array.from({ length: 13 }, (_, i) => `ABC1${String.fromCharCode(65 + i)}23`), ...Array.from({ length: 12 }, (_, i) => `ABC1${String(100 + i).slice(1)}4`)];
  const answers = [];
  for (const [i, plate] of plates.entries()) answers.push((await api('POST', '', { identifier: `MOTO-${100 + i}`, year: 2025, model: 'Model B', plate })).status);
  check('25 stored', answers.every((status) => status === 201) && stored() === 26, { rows: stored() });
  const all = [...(await api('GET', '?page=1')).body.data.items, ...(await api('GET', '?page=2')).body.data.items].map(({ plate }) => plate);
  check('the order of the API is the one the screen compares by (Not confirmed, 1)', JSON.stringify(all) === JSON.stringify([...all].sort((x, y) => (x < y ? -1 : 1))), all.join(' '));
  await a.press('Cancel'); await a.shows('Page 1 of 2, 26 motorcycles');
  check('UT-010: 20 of 26', (await a.plates()).length === 20 && (await a.pager()) === 'Page 1 of 2, 26 motorcycles', await a.pager());
  await a.picture('fleet-list');
  await a.press('Next'); await a.shows('Page 2 of 2');
  check('UT-011: the other 6, and "Next" closed', (await a.plates()).length === 6 && await a.run('[...document.querySelectorAll("button")].find((b) => b.textContent.trim() === "Next").disabled'), await a.plates());
  await a.picture('fleet-page-2');
  await a.press('Previous'); await a.shows('Page 1 of 2');
  check('"Previous" goes back', (await a.plates()).length === 20, await a.pager());
  await a.search('pqr');
  check('UT-012: only what has it', JSON.stringify(await a.plates()) === '["PQR2S34"]' && (await a.pager()) === '1 motorcycle', { plates: await a.plates(), pager: await a.pager() });
  await a.picture('fleet-filtered');
  await a.search('abc');
  check('a search with more than one page', (await a.pager()) === 'Page 1 of 2, 25 motorcycles', await a.pager());
  await a.search('zzz'); await a.shows('No plate has');
  check('UT-014', (await a.text()).includes('No plate has “zzz”'), 'No plate has “zzz”');
  await a.picture('fleet-no-match');
  await a.press('Clear the search'); await a.shows('Page 1 of 2, 26 motorcycles');
  check('"Clear the search" brings the whole list', (await a.plates()).length === 20, await a.pager());
  await a.toForm();
  await a.fill({ identifier: 'MOTO-900', year: '2024', model: 'Model C', plate: 'xyz9k87' }); a.calls.length = 0; await a.press('Register');
  await a.shows('Motorcycle XYZ9K87 registered'); await a.settled();
  const reads = a.calls.filter((call) => call.startsWith(LIST));
  check('its row marked in page 2, with 2 reads (Not confirmed, 3)', (await a.pager()) === 'Page 2 of 2, 27 motorcycles' && JSON.stringify(await a.marked()) === '["XYZ9K87"]' && reads.length === 2, { pager: await a.pager(), marked: await a.marked(), reads: reads.length });
  await a.picture('fleet-registered');

  console.log('\nC5. The database stops');
  await a.press('Notifications'); await a.shows('This screen is not built yet'); await a.press('Motorcycles'); await a.shows('Page 1 of 2');
  run('docker', ['stop', 'i28_db']);
  const timed = async (act, ask) => { const from = Date.now(); await act(); await until('the answer of the screen', ask, 45); return `${((Date.now() - from) / 1000).toFixed(1)} s`; };
  a.calls.length = 0;
  const forList = await timed(() => a.press('Search'), () => a.run('Boolean(document.querySelector("[role=alert]"))'));
  check('the list: the sentence of the API, read from a 500 of another origin (Not confirmed, 2 and 4)', (await a.alert()) === 'An error occurred while processing your request' && a.calls.includes(`${LIST} 500`), { alert: await a.alert(), calls: a.calls, after: forList });
  await a.picture('fleet-error');
  await a.toForm(); await a.fill({ ...PQR, plate: 'NEW1A23' }); a.calls.length = 0;
  const forRegistration = await timed(() => a.press('Register'), () => a.run('Boolean(document.querySelector("[role=alert]"))'));
  check('the registration: the sentence of the API, and what was typed stays (PA-102)', (await a.alert()) === 'An error occurred while processing your request' && a.calls.includes(`${REGISTER} 500`) && JSON.stringify(await a.typed()) === JSON.stringify(['MOTO-2024', '2024', 'Model A', 'NEW1A23']), { alert: await a.alert(), typed: await a.typed(), calls: a.calls, after: forRegistration });
  await a.picture('new-unexpected-error');
  run('docker', ['start', 'i28_db']);
  await until('the database and the API', async () => (await api('GET', '?page=1')).status === 200, 60);
  await a.hold('Request', (params) => { a.held = params; });
  await a.press('Register'); await a.shows('Registering'); await until('the request held', async () => a.held); await a.picture('new-loading');
  await a.send('Fetch.continueRequest', { requestId: a.held.requestId }); await a.release();
  await a.shows('Motorcycle NEW1A23 registered'); await a.settled();
  check('started again, it is registered', stored('NEW1A23') === 1, `${stored('NEW1A23')} row`);

  console.log('\nC6. The answer of a registration is lost after the API gave it');
  await a.toForm(); await a.fill({ ...PQR, identifier: 'MOTO-901', plate: 'LOS7A11' });
  let lost;
  await a.hold('Response', (params) => {
    if (params.request.method === 'POST') { lost = params.responseStatusCode; void a.send('Fetch.failRequest', { requestId: params.requestId, errorReason: 'ConnectionReset' }); } else void a.send('Fetch.continueRequest', { requestId: params.requestId });
  });
  await a.press('Register'); await a.shows('No answer arrived');
  check('UT-021, when the API had answered 201', lost === 201 && stored('LOS7A11') === 1, { answerDropped: lost, alert: await a.alert(), rows: stored('LOS7A11') });
  await a.picture('new-no-answer');
  await a.release();
  await a.press('Register'); await a.shows('Plate already exists');
  check('pressed again: "Plate already exists", one row', stored('LOS7A11') === 1, { alert: await a.alert(), rows: stored('LOS7A11') });
  await a.press('Cancel'); await a.settled(); await a.toForm(); await a.fill({ ...PQR, plate: 'LOS7A11' });
  await a.hold('Response', (params) => { void a.send('Fetch.failRequest', { requestId: params.requestId, errorReason: 'ConnectionReset' }); });
  await a.press('Register'); await a.shows('Open the list'); await a.release();
  await a.press('Open the list'); await a.settled(); await a.search('LOS');
  check('"Open the list" has it', JSON.stringify(await a.plates()) === '["LOS7A11"]', await a.plates());

  console.log('\nC7. The driver at /motorcycles/new');
  const d = await signedIn('driver');
  await d.go('/motorcycles/new'); await d.shows('may not open this page');
  check('UT-007, with nothing of the form', await d.run('!document.querySelector("form, nav")'), await d.text());
  await d.picture('forbidden');

  console.log('\nC8. The token ends with the form filled');
  await admin('', { method: 'PUT', body: JSON.stringify({ accessTokenLifespan: 20 }) });
  const e = await signedIn('admin'); await e.shows('Page 1 of 2'); await e.toForm();
  const late = { identifier: 'MOTO-902', year: '2026', model: 'Model D', plate: 'LAT3E00' };
  await e.fill(late);
  await sleep(52_000);
  e.calls.length = 0; await e.press('Register'); await e.shows('Motorcycle LAT3E00 registered'); await e.settled();
  const sent = e.calls.filter((call) => !call.includes('.well-known') && !call.startsWith(LIST));
  check('401, one renewal, 201', JSON.stringify(sent) === JSON.stringify([`${REGISTER} 401`, 'POST /protocol/openid-connect/token 200', `${REGISTER} 201`]), sent);
  const row = sql(`select "Identifier" || ' ' || "Year" || ' ' || "Model" from "Motorcycles" where "Plate" = 'LAT3E00'`);
  check('what was typed was not lost', row === 'MOTO-902 2026 Model D', row);

  console.log('\nC11. The token ended and the provider does not answer (PA-119)');
  await e.toForm(); await e.fill({ ...late, identifier: 'MOTO-903', plate: 'OUT4P19' });
  provider.stop();
  await sleep(52_000);
  e.calls.length = 0; await e.press('Register'); await e.shows('You were signed out', 45);
  check('put out, and told', (await e.url()) === '/signin/unavailable' && (await e.text()) === 'Rent a motorcycle by the day Sign-in is unavailable now. Try again later You were signed out The sign-in service did not answer, so your session there may still be open. On a shared computer, close the browser Try again', await e.text());
  check('one 401, nothing kept in the browser, nothing registered', e.calls.filter((call) => call === `${REGISTER} 401`).length === 1 && (await e.stored()) === '{"local":{},"session":{}}' && stored('OUT4P19') === 0, { calls: e.calls, kept: await e.stored(), rows: stored('OUT4P19') });
  await e.picture('signin-put-out');
  await provider.start();
  await e.press('Try again');
  // the provider may still know the person, and then asks for no password
  await until('the provider or the page', () => e.run('Boolean(document.querySelector("#password, app-shell nav"))'), 60);
  const asked = await e.run('Boolean(document.querySelector("#password"))');
  if (asked) await e.type('admin');
  await e.shows('Sign out');
  check('the provider back, "Try again" signs in anew', !(await e.text()).includes('signed out'), { passwordAsked: asked, url: await e.url() });

  console.log('\nC11, second part. The screen that asked for the renewal is left while the provider is silent');
  await e.press('Motorcycles'); await e.shows('Page 1 of 2');
  run('docker', ['pause', 'i28_keycloak']); // it takes the request and answers nothing
  await sleep(52_000);
  e.calls.length = 0; await e.press('Search');
  await until('the 401 of the list', async () => e.calls.includes(`${LIST} 401`));
  await e.press('Register a motorcycle');
  const left = await e.url();
  await e.shows('You were signed out', 45);
  check('left for the form, and put out from there', left === '/motorcycles/new' && (await e.url()) === '/signin/unavailable' && (await e.stored()) === '{"local":{},"session":{}}', { left, url: await e.url(), text: await e.text() });
  run('docker', ['unpause', 'i28_keycloak']);

  console.log('\nC9. The console of every tab, in every step');
  browser.checkConsole();

  if (ofPrototype) await prototype();
}

/** The same states of the prototype, without its bar and its notes, to be read beside the ones above. */
async function prototype() {
  const tab = await Tab.open(await browser.person());
  const page = pathToFileURL(resolve('docs/prototype/index.html')).href;
  for (const state of ['fleet-loading', 'fleet-empty', 'fleet-list', 'fleet-page-2', 'fleet-filtered', 'fleet-no-match', 'fleet-error', 'fleet-registered', 'new-form', 'new-loading', 'new-fields', 'new-plate-exists', 'new-no-answer']) {
    await tab.go('about:blank'); await tab.go(`${page}#${state}`); await sleep(700);
    await tab.run('for (const id of ["bar", "notes"]) document.getElementById(id)?.remove()');
    await pictureOf(tab, ofPrototype, `prototype-${state}`);
  }
}

let stopped;
try { await checks(); } catch (error) { stopped = error; }
process.exit(await browser.close(stopped));
