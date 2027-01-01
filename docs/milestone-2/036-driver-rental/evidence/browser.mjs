// B1 to B18 of the plan of #36: the rental in a real browser, with the API and the database of the disposable copy.
//   folder=$(bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh make)
//   node docs/milestone-2/036-driver-rental/evidence/browser.mjs "$(cygpath -m "$folder")" [pictures] [pictures of the prototype]
//   bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh remove "$folder"
// It takes about eight minutes after the images. The copy gets a higher limit of requests. It reads no ".env".
import { execFile, execFileSync } from 'node:child_process';
import { randomBytes, randomUUID } from 'node:crypto';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { setTimeout as sleep } from 'node:timers/promises';

import { API, PAGE, check, localCopy, openBrowser, until } from '../../../tools/local-browser.mjs';

const [copy, pictures, ofPrototype] = process.argv.slice(2);
if (!copy) throw new Error('usage: node browser.mjs <folder of the copy> [folder of the pictures] [folder of the prototype ones]');
const { stack, secret, run, admin, start, token } = localCopy(copy);
const browser = await openBrowser();
browser.knows(secret);

const STILL = 'Your first request is still being processed. Trying again in a moment';
const NO_ANSWER = 'No answer arrived. Try again: you will not rent twice';
const UNSURE = 'We do not know how your last request to rent ended. You may have a rental already. My rentals';
const HAS = 'Driver already has an active rental';
const FAILED = 'An error occurred while processing your request';

// ---- The database ----
const psql = ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'postgres', '-d', 'motorcycle_rental_dev', '-v', 'ON_ERROR_STOP=1', '-tAc'];
const sql = (query) => run('docker', [...psql, query]).trim();
const rentals = () => sql('select row_to_json(r) from "Rentals" r order by "CreatedAt"').split('\n').filter(Boolean).map((line) => JSON.parse(line));
const clean = () => sql('delete from "Payments"; delete from "Rentals"; delete from "IdempotencyKeys"');
/** Holds the rows of the motorcycles, as another request would, for these seconds. */
function hold(seconds) {
  const done = new Promise((ok, fail) => execFile('docker', [...psql, `begin; select 1 from "Motorcycles" for update; select pg_sleep(${seconds}); rollback`], { cwd: stack }, (error) => (error ? fail(error) : ok())));
  return { done, began: until('the rows held', async () => sql("select count(*) from pg_stat_activity where query like '%pg_sleep(%' and state = 'active' and pid <> pg_backend_pid()") !== '0') };
}

// ---- The API, by the script ----
async function api(person, method, path, body, key) {
  const form = body instanceof FormData;
  const answer = await fetch(`${API[0]}/api${path}`, {
    method,
    headers: { authorization: `Bearer ${await token(person)}`, ...(body && !form && { 'content-type': 'application/json' }), ...(key && { 'idempotency-key': key }) },
    body: form ? body : body && JSON.stringify(body),
  });
  return { status: answer.status, body: await answer.json().catch(() => null) };
}
const bikes = {};
let made = 0;
async function motorcycle(plate, model = 'Model A') {
  made += 1;
  const answer = await api('admin', 'POST', '/admin/motorcycles', { identifier: `MOTO-${made}`, year: 2027, model, plate });
  if (answer.status !== 201) throw new Error(`the motorcycle ${plate}: ${answer.status}`);
  return (bikes[plate] = answer.body.data.id);
}
async function register(person, cnpj, cnhNumber) {
  const { body } = await api(person, 'POST', '/drivers', { name: `Driver ${person}`, cnpj, birthDate: '1990-05-15', cnhNumber, cnhType: 'A' });
  const form = new FormData();
  form.append('file', new Blob([Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhWpOIQAAAABJRU5ErkJggg==', 'base64')]), 'licence.png');
  await api(person, 'POST', `/drivers/${body.data.id}/cnh-image`, form);
  return body.data.id;
}
const rent = (person, plate, plan = 'Days7') => api(person, 'POST', '/rentals', { motorcycleId: bikes[plate], plan }, randomUUID());
/** A second driver, of the script only. */
async function secondPerson() {
  secret.second = randomBytes(24).toString('hex');
  const username = 'second@example.test';
  await admin('/users', { method: 'POST', body: JSON.stringify({ username, email: username, firstName: 'Second', lastName: 'Driver', enabled: true, emailVerified: true, credentials: [{ type: 'password', value: secret.second, temporary: false }] }) });
  const [{ id }] = await admin(`/users?username=${username}&exact=true`);
  await admin(`/users/${id}/role-mappings/realm`, { method: 'POST', body: JSON.stringify([await admin('/roles/driver')]) });
}

// ---- The browser ----
const layouts = [];
class Tab extends browser.Tab {
  /** The requests to rent: the key of each, its body and when it left. */
  rents = [];
  heard(method, params) {
    if (method === 'Fetch.requestPaused') {
      if (params.request.method === 'OPTIONS') void this.send(params.responseStatusCode ? 'Fetch.continueResponse' : 'Fetch.continueRequest', { requestId: params.requestId });
      else this.held = params;
      return;
    }
    if (method === 'Network.responseReceived' && params.type === 'Document' && params.response.url.startsWith(PAGE)) this.policy = params.response.headers['Content-Security-Policy'];
    const request = params.request;
    if (method === 'Network.requestWillBeSent' && request.method === 'POST' && request.url === `${API[0]}/api/rentals`) this.rents.push({ key: request.headers['Idempotency-Key'], body: request.postData, at: Date.now() });
    super.heard(method, params);
  }
  called() { return this.calls.filter((call) => !call.includes('.well-known')).map((call) => call.replace(/[0-9a-f-]{36}/, '{id}')); }
  said(selector) { return this.run(`[...document.querySelectorAll(${JSON.stringify(selector)})].map((e) => e.textContent.replace(/\\s+/g, ' ').trim())`); }
  alerts() { return this.said('[role=alert] p'); }
  unsure() { return this.said('.unsure p'); }
  facts() { return this.said('.facts > div'); }
  actions() { return this.said('.actions > *'); }
  /** Holds the requests, or the answers, of an address; "held" is the one stopped. */
  async holds(path, requestStage = 'Request') { this.held = undefined; await this.send('Fetch.enable', { patterns: [{ urlPattern: `${API[0]}${path}`, requestStage }] }); }
  async release() { await this.send('Fetch.continueRequest', { requestId: this.held.requestId }); await this.send('Fetch.disable'); }
  /** The answer is lost after the API did the work. */
  async cut() {
    const { responseStatusCode } = await until('the answer held', async () => this.held, 45);
    await this.send('Fetch.failRequest', { requestId: this.held.requestId, errorReason: 'ConnectionReset' });
    await this.send('Fetch.disable');
    return responseStatusCode;
  }
  /** By the menu to the list, read again, and this motorcycle to the confirmation. */
  async choose(plate) {
    await this.press('My rentals');
    await until('My rentals', async () => (await this.url()) === '/rentals');
    await this.press('Rent');
    await this.shows(plate);
    await this.run(`[...document.querySelectorAll('.cards button')].find((b) => b.getAttribute('aria-label').endsWith(${JSON.stringify(plate)})).click()`);
    await this.shows('Check and confirm');
  }
  async confirm() { await this.press('Confirm the rental'); }
}

/** The whole page at the four widths, and what does not fit or is too small to press. */
async function picture(tab, name) {
  if (pictures) mkdirSync(pictures, { recursive: true });
  for (const width of [1100, 550, 390, 320]) {
    const size = (height) => tab.send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: false });
    await size(500);
    await size(await tab.run('Math.max(500, document.documentElement.scrollHeight)'));
    layouts.push({ name, width, ...(await tab.run(`({ overflow: document.documentElement.scrollWidth - document.documentElement.clientWidth,
      small: [...document.querySelectorAll('button, a, label.plan')].filter((el) => !el.closest('.message p') && el.getBoundingClientRect().height < 44).map((el) => el.textContent.trim()) })`)) });
    if (pictures && (width === 1100 || width === 390)) await tab.savePicture(join(pictures, `36-${name}-${width}.png`));
  }
  await tab.send('Emulation.clearDeviceMetricsOverride');
  // the page is laid out again before the next click reads where a button is
  await sleep(300);
}

/** The states of the prototype that the screens copy. */
async function prototypePictures() {
  if (!ofPrototype) return;
  mkdirSync(ofPrototype, { recursive: true });
  const tab = await Tab.open(await browser.person());
  const base = pathToFileURL(resolve(import.meta.dirname, '../../../prototype/index.html')).href;
  for (const name of ['available-list', 'available-empty', 'confirm-form', 'confirm-done', 'confirm-has-rental', 'confirm-motorcycle-taken', 'confirm-no-answer', 'confirm-still-running', 'rentals-list', 'rentals-empty', 'rental-active', 'rental-not-found']) {
    for (const width of [1100, 390]) {
      await tab.send('Emulation.setDeviceMetricsOverride', { width, height: 900, deviceScaleFactor: 1, mobile: false });
      await tab.send('Page.navigate', { url: 'about:blank' });
      await tab.send('Page.navigate', { url: `${base}#${name}` });
      await sleep(700);
      await tab.savePicture(join(ofPrototype, `${name}-${width}.png`));
    }
  }
}

/** The screen after a refusal, next to what the API answers the script for the same case. */
async function refusal(tab, what, plate, ways, extra = []) {
  await tab.confirm();
  await until(`the refusal of ${what}`, async () => JSON.stringify(await tab.actions()) === JSON.stringify(ways));
  const before = rentals().length;
  const answer = await rent('driver', plate);
  check(`B3 ${what}: the sentence of the screen is the one of the API, and no row is added`, JSON.stringify(await tab.alerts()) === JSON.stringify([answer.body.detail]) && rentals().length === before, { screen: await tab.alerts(), api: `${answer.status} ${answer.body.detail}`, advice: await tab.said('p.advice'), ways });
  check(`B3 ${what}: the words under it`, JSON.stringify(await tab.said('p.advice')) === JSON.stringify(extra), await tab.said('p.advice'));
}

async function checks() {
  const file = join(stack, 'docker-compose.yml');
  writeFileSync(file, readFileSync(file, 'utf8').replace(/^( +)Swagger__Enabled: "true"$/m, '$&\n$1RateLimit__PermitsPerMinute: "1000"'));
  start('api', 'keycloak', 'web');
  await prototypePictures();
  for (const [plate, model] of [['ABC1D23', 'Model A'], ['DEF4G56', 'Model A'], ['XYZ9K87', 'Model A'], ['BRA2E19', 'Model B'], ['JKL1234', 'Model C'], ['MNO5P67', 'Model C'], ['PQR2S34', 'Model D']]) await motorcycle(plate, model);
  // a page holds 20: these come last by the model, and make the second one
  for (let i = 10; i < 26; i += 1) await motorcycle(`TUV3W${i}`, 'Model Z');
  const context = await browser.person();
  const d = await Tab.open(context);

  console.log('\nB13. Before the registration');
  await d.signIn('driver');
  await d.press('My rentals'); await d.shows('You are not registered as a driver yet');
  check('My rentals of who is not registered', (await d.actions()).length === 0 && (await d.text()).includes('Sign up'), await d.text());
  const me = await register('driver', '12345678000195', '12345678901');
  await d.press('Rent'); await d.press('My rentals'); await d.shows('You have no rental yet');
  await picture(d, 'rentals-empty');

  console.log('\nB2. Pages, and the plan kept');
  await d.press('Rent'); await d.shows('2. Motorcycle');
  await picture(d, 'available');
  await d.run('document.querySelectorAll("input[type=radio]")[1].click()');
  await d.press('Next'); await d.shows('Page 2 of');
  const second = await d.run('document.querySelector(".cards .plate").textContent');
  const marked = await d.run('[...document.querySelectorAll("input[type=radio]")].findIndex((r) => r.checked)');
  await d.press('Choose'); await d.shows('Check and confirm');
  check('B2 the plan stays on page 2, and the motorcycle chosen there is the one of the confirmation', marked === 1 && (await d.said('.bike .plate'))[0] === second && (await d.facts())[0] === 'Plan15 days', { marked, second, bike: await d.said('.bike .plate'), facts: await d.facts() });

  console.log('\nB1. The driver rents by the screens');
  await d.press('Rent'); await d.shows('2. Motorcycle');
  await d.run('document.querySelectorAll("input[type=radio]")[0].click()');
  await d.choose('ABC1D23');
  const shown = await d.facts();
  await picture(d, 'confirm');
  await d.confirm(); await d.shows('Rented. It starts tomorrow');
  await picture(d, 'confirm-done');
  const [row, ...others] = rentals();
  const long = (day) => new Date(`${day}T00:00:00Z`).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' });
  check('B1 one active row, with the dates and the total that were shown', others.length === 0 && row.Status === 'Active' && shown[1] === `Starts${long(row.StartDate)}` && shown[2] === `Expected end${long(row.ExpectedEndDate)}` && shown[4] === `TotalR$ ${Number(row.TotalAmount).toFixed(2)}`, { shown, row: [row.Status, row.StartDate, row.ExpectedEndDate, row.TotalAmount] });
  await d.press('Rent'); await d.shows('2. Motorcycle');
  check('B1 the motorcycle is no longer in the list', !(await d.said('.cards .plate')).includes('ABC1D23'), await d.said('.cards .plate'));

  console.log('\nB13 and B14. The rentals');
  await d.press('My rentals'); await d.shows('Open this rental');
  await d.press('Open this rental'); await d.shows('Return this motorcycle');
  check('B13 one active rental, with model and plate', (await d.said('.bike .plate'))[0] === 'ABC1D23' && (await d.said('.bike p'))[0] === 'Model AActive', { bike: await d.said('.bike p'), facts: await d.facts() });
  await picture(d, 'rental-active');
  d.calls.length = 0;
  await d.press('Return this motorcycle'); await d.shows('This screen is not built yet'); await sleep(1500);
  check('B14 the screen that is not built, and no request', d.called().length === 0 && (await d.said('h1'))[0] === 'Return this motorcycle', { url: (await d.url()).replace(/[0-9a-f-]{36}/, '{id}'), calls: d.called() });
  const returned = await api('driver', 'POST', `/rentals/${row.Id}/return`, { returnDate: row.ExpectedEndDate });
  await rent('driver', 'DEF4G56');
  await d.press('My rentals'); await d.shows('Completed');
  check('B13 the list, newest first, with the returned one and what was charged', returned.status === 200 && JSON.stringify(await d.said('.rental .plate')) === JSON.stringify(['DEF4G56', 'ABC1D23']) && (await d.said('.rental .facts'))[1].includes('ChargedR$ 210.00'), { cards: await d.said('.rental .bike p'), facts: await d.said('.rental .facts') });
  await picture(d, 'rentals');
  await d.go(`/rentals/${row.Id}`); await d.shows('Back to my rentals', 60);
  check('B13 a returned one by its address (D296)', (await d.said('.bike p'))[0] === 'Model ACompleted' && JSON.stringify(await d.actions()) === JSON.stringify(['Back to my rentals']), await d.text());
  await picture(d, 'rental-completed');
  await secondPerson();
  await register('second', '11222333000181', '98765432109');
  const theirs = (await rent('second', 'JKL1234')).body.data.id;
  for (const [what, id] of [['an unknown id', '00000000-0000-0000-0000-000000000001'], ['the rental of another driver', theirs], ['a text that is not an id', 'abc']]) {
    await d.go(`/rentals/${id}`); await d.shows('Rental not found', 60);
    check(`B13 ${what}`, JSON.stringify(await d.actions()) === JSON.stringify(['See my rentals']), await d.alerts());
  }
  await picture(d, 'rental-not-found');
  await d.shows('See my rentals');

  console.log('\nB3. Each refusal, caused for real');
  const fresh = async (plate) => { clean(); await d.choose(plate); };
  await fresh('XYZ9K87'); sql(`update "Drivers" set "CNHType" = 'B' where "Id" = '${me}'`);
  await refusal(d, 'category B', 'XYZ9K87', ['See my registration'], ['Your licence is of category B.']);
  await d.press('See my registration'); await d.shows('Only A or AB can rent');
  check('B3 category B: the way out', (await d.url()) === '/registration', await d.url());
  sql(`update "Drivers" set "CNHType" = 'A' where "Id" = '${me}'`);

  await fresh('XYZ9K87'); await rent('driver', 'BRA2E19');
  await refusal(d, 'an active rental', 'XYZ9K87', ['See my rentals'], ['Return that motorcycle before renting another.']);
  await picture(d, 'confirm-has-rental');
  await d.press('See my rentals'); await d.shows('Open this rental');

  await motorcycle('ZZZ1Z11', 'Model A'); await fresh('ZZZ1Z11');
  const removed = await api('admin', 'DELETE', `/admin/motorcycles/${bikes.ZZZ1Z11}`);
  await refusal(d, 'the motorcycle removed', 'ZZZ1Z11', ['Choose another motorcycle']);
  await d.press('Choose another motorcycle'); await d.shows('2. Motorcycle');
  check('B3 removed: the way out', removed.status < 300 && (await d.url()) === '/rent', { removed: removed.status });

  await fresh('XYZ9K87'); await rent('second', 'XYZ9K87');
  await refusal(d, 'rented by another driver', 'XYZ9K87', ['Choose another motorcycle'], ['Someone rented it first. Nothing was charged.']);
  await picture(d, 'confirm-taken');
  await d.press('Choose another motorcycle'); await d.shows('2. Motorcycle');
  check('B3 taken: the list without it', !(await d.said('.cards .plate')).includes('XYZ9K87'), await d.said('.cards .plate'));

  await fresh('XYZ9K87'); sql(`update "Drivers" set "CNHImageUrl" = null where "Id" = '${me}'`);
  await refusal(d, 'no photo', 'XYZ9K87', ['Send the photo']);

  console.log('\nB4. The photo is sent, and the same choice again');
  await d.press('Send the photo'); await d.shows('Photo of your licence');
  check('B3 no photo: the way out', (await d.url()) === '/registration/photo', await d.url());
  const form = new FormData();
  form.append('file', new Blob([Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhWpOIQAAAABJRU5ErkJggg==', 'base64')]), 'licence.png');
  await api('driver', 'POST', `/drivers/${me}/cnh-image`, form);
  const refused = d.rents.at(-1).key;
  await d.choose('XYZ9K87'); await d.confirm(); await d.shows('Rented. It starts tomorrow');
  check('B4 rented: the refusal was not repeated', rentals().length === 1 && d.rents.at(-1).key !== refused, { keys: 'another', rows: rentals().length });

  await fresh('XYZ9K87'); sql('delete from "Payments"; delete from "Rentals"'); sql(`delete from "Drivers" where "Id" = '${me}'`);
  await refusal(d, 'not registered', 'XYZ9K87', ['Sign up']);
  await d.press('Sign up'); await d.shows('Only A or AB can rent');
  check('B3 not registered: the way out', (await d.url()) === '/registration/sign-up', await d.url());
  await register('driver', '12345678000195', '12345678901');

  console.log('\nB3 and B5. Held by a transaction, and "Try again"');
  await fresh('XYZ9K87');
  let held = hold(14); await held.began;
  await d.confirm(); await d.shows('Try again', 30);
  const busy = await rent('driver', 'XYZ9K87');
  check('B3 busy: the sentence of the screen is the one of the API, and no row', JSON.stringify(await d.alerts()) === JSON.stringify([busy.body.detail]) && rentals().length === 0, { screen: await d.alerts(), api: `${busy.status} ${busy.body.detail}` });
  await picture(d, 'confirm-busy');
  await held.done;
  const before = d.rents.at(-1).key;
  await d.press('Try again'); await d.shows('Rented. It starts tomorrow');
  check('B5 rented, with another key', d.rents.at(-1).key !== before && rentals().length === 1, { rows: rentals().length });

  console.log('\nB6. The answer is cut after the API did the work');
  await fresh('XYZ9K87');
  await d.holds('/api/rentals', 'Response'); d.rents.length = 0;
  await d.confirm();
  const status = await d.cut();
  await d.shows(NO_ANSWER);
  await picture(d, 'confirm-no-answer');
  check('B6 the state of no answer, with the row stored', status === 201 && rentals().length === 1 && JSON.stringify(await d.unsure()) === JSON.stringify([UNSURE]), { status, unsure: await d.unsure() });
  await d.press('Try again'); await d.shows('Rented. It starts on');
  check('B6 "Rented. It starts on ...", one row, and both requests with the same key', rentals().length === 1 && d.rents.length === 2 && d.rents[0].key === d.rents[1].key, { rows: rentals().length, sent: d.rents.length, sameKey: d.rents[0].key === d.rents[1]?.key });

  console.log('\nB7. The same, then another motorcycle');
  await fresh('XYZ9K87');
  await d.holds('/api/rentals', 'Response');
  await d.confirm(); await d.cut(); await d.shows(NO_ANSWER);
  await d.choose('BRA2E19');
  check('B7 the doubt on the confirmation of another choice', (await d.unsure()).length === 1, await d.unsure());
  await d.confirm(); await d.shows(HAS);
  check('B7 "Driver already has an active rental", one row, and the doubt is gone', rentals().length === 1 && (await d.unsure()).length === 0 && JSON.stringify(await d.actions()) === JSON.stringify(['See my rentals']), { rows: rentals().length, alerts: await d.alerts() });

  console.log('\nB8. Leave while the request is held, then return');
  await fresh('XYZ9K87');
  await d.holds('/api/rentals', 'Response');
  await d.confirm();
  await until('the answer held', async () => d.held);
  await d.press('My registration'); await d.shows('Licence photo');
  await d.send('Fetch.disable');
  await d.press('Rent'); await d.shows('2. Motorcycle');
  check('B8 the list warns', JSON.stringify(await d.unsure()) === JSON.stringify([UNSURE]), await d.unsure());
  await picture(d, 'available-unsure');
  await d.press('My rentals'); await d.shows('Open this rental');
  check('B8 My rentals has it', (await d.said('.rental .plate'))[0] === 'XYZ9K87', await d.said('.rental .plate'));

  console.log('\nB9. The first request held in the database and its answer cut');
  // another tab of the same person: the page of the first keeps what it does not know
  await d.go('/rent'); await d.shows('2. Motorcycle', 60);
  clean();
  sql(`create function slow_rental() returns trigger language plpgsql as $$ begin perform pg_sleep(14); return new; end $$; create trigger slow before insert on "Rentals" for each row execute function slow_rental()`);
  await d.choose('XYZ9K87');
  await d.holds('/api/rentals'); d.rents.length = 0;
  await d.confirm();
  const first = await until('the request held', async () => d.held);
  // the API receives it from the script, as the page wrote it, and the page is told that the connection was lost
  const lost = api('driver', 'POST', '/rentals', JSON.parse(first.request.postData), first.request.headers['Idempotency-Key']);
  await sleep(1000);
  await d.cut();
  await d.shows(NO_ANSWER);
  d.rents.length = 0;
  await d.press('Try again'); await d.shows(STILL);
  await picture(d, 'confirm-still-running');
  await d.shows('Rented. It starts on', 45);
  const between = d.rents.slice(1).map((r, i) => r.at - d.rents[i].at);
  check('B9 repeats 3 seconds apart, then rented when it is let go, one row, one key', (await lost).status === 201 && between.length >= 2 && between.every((ms) => ms >= 2900 && ms < 4500) && new Set(d.rents.map((r) => r.key)).size === 1 && rentals().length === 1, { between, rows: rentals().length });
  sql('drop trigger slow on "Rentals"; drop function slow_rental()');

  console.log('\nB10. A claim with no answer, as a process that died leaves it');
  await fresh('XYZ9K87');
  await d.holds('/api/rentals', 'Response');
  await d.confirm(); await d.cut(); await d.shows(NO_ANSWER);
  sql(`update "IdempotencyKeys" set "Status" = null, "ContentType" = null, "Location" = null, "Body" = null, "ExpiresAt" = now() + interval '60 seconds'`);
  const from = Date.now(); d.rents.length = 0;
  await d.press('Try again'); await d.shows(STILL);
  await d.shows(HAS, 100);
  const seconds = Math.round((Date.now() - from) / 1000);
  check('B10 still running for the 60 seconds, then "already has a rental", one row (FT-070)', seconds >= 55 && seconds <= 70 && rentals().length === 1, { seconds, sent: d.rents.length });

  console.log('\nB11. The database stops, then the confirmation');
  await fresh('XYZ9K87');
  run('docker', ['stop', 'i28_db']);
  await d.confirm(); await d.shows(FAILED, 45);
  await picture(d, 'confirm-500');
  check('B11 the 500 with its sentence and the choice (PA-102)', (await d.said('.bike .plate'))[0] === 'XYZ9K87' && (await d.unsure()).length === 1 && d.called().includes('POST /api/rentals 500') && !(await d.text()).includes('Nothing was'), { alerts: await d.alerts(), actions: await d.actions() });
  run('docker', ['start', 'i28_db']);
  await until('the database and the API', async () => (await api('driver', 'GET', '/drivers/me')).status === 200, 60);
  await d.press('Try again'); await d.shows('Rented. It starts');
  check('B11 then one row', rentals().length === 1, rentals().length);

  console.log('\nB12. A token that has ended, then the confirmation');
  clean();
  await admin('', { method: 'PUT', body: JSON.stringify({ accessTokenLifespan: 20 }) });
  const t = await Tab.open(await browser.person());
  await t.signIn('driver'); await t.choose('XYZ9K87');
  await sleep(52_000);
  t.calls.length = 0;
  await t.confirm(); await t.shows('Rented. It starts tomorrow');
  await admin('', { method: 'PUT', body: JSON.stringify({ accessTokenLifespan: 300 }) });
  check('B12 401, one renewal, 201, one row', JSON.stringify(t.called()) === JSON.stringify(['POST /api/rentals 401', 'POST /protocol/openid-connect/token 200', 'POST /api/rentals 201']) && rentals().length === 1 && t.rents.length === 2 && t.rents[0].key === t.rents[1].key, t.called());

  console.log('\nB15. The whole path with the keyboard only');
  clean();
  const k = await Tab.open(await browser.person());
  const invisible = [];
  const key = async (name, code, extra = {}) => {
    for (const type of ['keyDown', 'keyUp']) await k.send('Input.dispatchKeyEvent', { type, key: name, code: name, windowsVirtualKeyCode: code, ...(type === 'keyDown' && extra) });
  };
  const here = () => k.run('(() => { const el = document.activeElement; return { tag: el.tagName, name: el.getAttribute("aria-label") || el.textContent.trim(), ring: getComputedStyle(el).outlineStyle !== "none" }; })()');
  async function tabTo(name) {
    for (let i = 0; i < 40; i += 1) {
      await k.key('Tab');
      const at = await here();
      if (at.name === name || (name === 'plan' && at.tag === 'INPUT')) { if (!at.ring) invisible.push(name); return; }
    }
    throw new Error(`Tab does not reach "${name}"`);
  }
  await k.go('/'); await k.shows('Sign in to choose');
  await tabTo('Sign in'); await k.key('Enter'); await k.type('driver'); await k.shows('My rentals');
  await tabTo('Rent'); await k.key('Enter'); await k.shows('2. Motorcycle');
  await tabTo('plan');
  await key('ArrowDown', 40); await key('ArrowDown', 40); await key('ArrowUp', 38);
  await sleep(300);
  const chosen = await k.run('[...document.querySelectorAll("input[type=radio]")].findIndex((r) => r.checked)');
  check('B15 the arrows change the plan', chosen === 1, chosen);
  await tabTo('Choose Model A, XYZ9K87'); await k.key('Enter'); await k.shows('Check and confirm');
  const opened = await until('the focus', async () => (await here()).tag === 'H1' && here());
  await tabTo('Confirm the rental'); await k.key('Enter'); await k.shows('Rented. It starts tomorrow');
  const done = await until('the focus', async () => (await here()).tag === 'H1' && here());
  await tabTo('See my rentals'); await k.key('Enter'); await k.shows('Open this rental');
  await tabTo('Open this rental'); await k.key('Enter'); await k.shows('Return this motorcycle');
  check('B15 the path is completed, the focus visible at every stop and on the title of each state of the confirmation', invisible.length === 0 && rentals().length === 1, { invisible, opened: opened.name, done: done.name, ringOfTheTitle: done.ring });

  console.log('\nB16. Contrast, from the computed colours');
  await d.go('/rent'); await d.shows('2. Motorcycle', 60);
  const contrast = `(() => {
    const rgb = (c) => c.match(/[\\d.]+/g).map(Number);
    const light = (c) => { const [r, g, b] = rgb(c).slice(0, 3).map((v) => { v /= 255; return v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4; }); return 0.2126 * r + 0.7152 * g + 0.0722 * b; };
    const ratio = (a, b) => { const [x, y] = [light(a), light(b)].sort((p, q) => q - p); return (x + 0.05) / (y + 0.05); };
    const back = (el) => { for (; el; el = el.parentElement) { const c = getComputedStyle(el).backgroundColor; if (rgb(c)[3] !== 0) return c; } return 'rgb(255, 255, 255)'; };
    const texts = [...document.querySelectorAll('main *')].filter((el) => [...el.childNodes].some((n) => n.nodeType === 3 && n.textContent.trim()) && !el.closest(':disabled, .mark'));
    const borders = [...document.querySelectorAll('main button:not(:disabled), main a.button, main input')].filter((el) => el.type !== 'radio' && parseFloat(getComputedStyle(el).borderTopWidth) > 0);
    return {
      texts: texts.length, borders: borders.length,
      lowText: texts.map((el) => [el.textContent.trim().slice(0, 30), ratio(getComputedStyle(el).color, back(el))]).filter(([, r]) => r < 4.5),
      lowBorder: borders.map((el) => [el.textContent.trim(), ratio(getComputedStyle(el).borderTopColor, back(el.parentElement))]).filter(([, r]) => r < 3),
      focus: ratio('rgb(11, 74, 158)', back(document.body)),
    };
  })()`;
  const measured = [];
  for (const [what, open] of [['the list', async () => {}], ['the confirmation', async () => d.choose('BRA2E19')], ['the refusal', async () => { await d.confirm(); await d.shows(HAS); }], ['My rentals', async () => { await d.press('My rentals'); await d.shows('Open this rental'); }], ['one rental', async () => { await d.press('Open this rental'); await d.shows('Return this motorcycle'); }]]) {
    await open();
    measured.push({ screen: what, ...(await d.run(contrast)) });
  }
  check('B16 4.5 for the texts, 3 for the borders of the controls and for the focus', measured.every((m) => m.lowText.length === 0 && m.lowBorder.length === 0 && m.focus >= 3), measured);

  console.log('\nB17. The four widths');
  check('B17 no horizontal scroll, and what is pressed has 44 pixels', layouts.every((l) => l.overflow <= 0 && l.small.length === 0), layouts.filter((l) => l.overflow > 0 || l.small.length));
  console.log(`     measured: ${layouts.length} times, on ${[...new Set(layouts.map((l) => l.name))].join(', ')}`);

  console.log('\nB18. The console of every tab, in every step');
  browser.checkConsole();
  const page = (await fetch(PAGE)).headers.get('content-security-policy');
  const byCurl = execFileSync('curl', ['-sSI', PAGE], { encoding: 'utf8' }).match(/^content-security-policy: (.*)$/im)?.[1].trim();
  check('B18 the policy that curl receives is the one of the server, and the antivirus changes none', page === byCurl, byCurl);
  // an antivirus that reads the traffic of the browser adds its own address to the policy: without it, the same directives
  const own = (policy) => policy.replace(/ (http|ws):\/\/[\w.-]*kaspersky-labs\.com/g, '').split(';').map((d) => d.trim()).filter((d) => d && d !== 'frame-src').sort().join('; ');
  check('B18 the policy that the browser received has the same directives, but for the address of the antivirus', own(d.policy) === own(page), own(d.policy));
}

let stopped;
try { await checks(); } catch (error) { stopped = error; }
process.exit(await browser.close(stopped));
