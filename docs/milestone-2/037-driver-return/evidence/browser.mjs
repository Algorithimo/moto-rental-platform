// R1 to R10 of the plan of #37: the return in a real browser, with the API and the database of the disposable copy.
//   folder=$(bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh make)
//   node docs/milestone-2/037-driver-return/evidence/browser.mjs "$(cygpath -m "$folder")" [pictures] [pictures of the prototype]
//   bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh remove "$folder"
// It takes about four minutes after the images. The copy gets a higher limit of requests. It reads no ".env".
import { execFileSync } from 'node:child_process';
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
const NO_ANSWER = 'No answer arrived. Try again: the motorcycle will not be returned twice';
const FAILED = 'An error occurred while processing your request';
const NOT_ACTIVE = 'Rental is not active';

// ---- The database ----
const sql = (query) => run('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'postgres', '-d', 'motorcycle_rental_dev', '-v', 'ON_ERROR_STOP=1', '-tAc', query]).trim();
const rentals = (driver) => sql(`select row_to_json(r) from "Rentals" r where "DriverId" = '${driver}' order by "CreatedAt"`).split('\n').filter(Boolean).map((line) => JSON.parse(line));
const clean = (driver) => sql(`delete from "Payments" where "RentalId" in (select "Id" from "Rentals" where "DriverId" = '${driver}'); delete from "Rentals" where "DriverId" = '${driver}'`);
/** A day of the calendar, this many days after another. */
const plus = (day, days) => new Date(Date.parse(`${day.slice(0, 10)}T00:00:00Z`) + days * 86_400_000).toISOString().slice(0, 10);
const long = (day) => new Date(`${day.slice(0, 10)}T00:00:00Z`).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' });
const money = (value) => `R$ ${Number(value).toFixed(2)}`;
const move = (id, startDate, days = 7) => sql(`update "Rentals" set "StartDate" = '${startDate}', "ExpectedEndDate" = '${plus(startDate, days)}' where "Id" = '${id}'`);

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
const sentenceOf = ({ body }) => body.detail ?? Object.values(body.errors)[0][0];
const bikes = {};
let made = 0;
async function motorcycle(plate) {
  made += 1;
  const answer = await api('admin', 'POST', '/admin/motorcycles', { identifier: `MOTO-${made}`, year: 2027, model: 'Model A', plate });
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
const rent = async (person, plate, plan = 'Days7') => (await api(person, 'POST', '/rentals', { motorcycleId: bikes[plate], plan }, randomUUID())).body.data;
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
  /** The posts of this tab to rent, simulate and return: the address, the key, the body and the id of each. */
  posts = [];
  heard(method, params) {
    if (method === 'Fetch.requestPaused') {
      if (params.request.method === 'OPTIONS') void this.send(params.responseStatusCode ? 'Fetch.continueResponse' : 'Fetch.continueRequest', { requestId: params.requestId });
      else this.held = params;
      return;
    }
    if (method === 'Network.responseReceived' && params.type === 'Document' && params.response.url.startsWith(PAGE)) this.policy = params.response.headers['Content-Security-Policy'];
    const request = params.request;
    if (method === 'Network.requestWillBeSent' && request.method === 'POST' && request.url.startsWith(`${API[0]}/api/rentals`)) {
      this.posts.push({ id: params.requestId, url: request.url.replace(API[0], '').replace(/[0-9a-f-]{36}/, '{id}'), key: request.headers['Idempotency-Key'], body: request.postData, at: Date.now() });
    }
    super.heard(method, params);
  }
  sent(url) { return this.posts.filter((post) => post.url === url); }
  /** The body of the answer that the page received to its last post of this address. */
  async answered(url) { return JSON.parse((await this.send('Network.getResponseBody', { requestId: this.sent(url).at(-1).id })).body); }
  said(selector) { return this.run(`[...document.querySelectorAll(${JSON.stringify(selector)})].map((e) => e.textContent.replace(/\\s+/g, ' ').trim())`); }
  alerts() { return this.said('[role=alert] p'); }
  facts() { return this.said('.facts > div'); }
  actions() { return this.said('.actions > *'); }
  date() { return this.run('document.querySelector("#return-date").value'); }
  setDate(date) { return this.run(`(() => { const field = document.querySelector('#return-date'); field.value = ${JSON.stringify(date)}; field.dispatchEvent(new Event('input', { bubbles: true })); })()`); }
  /** A key as the keyboard sends it, which is what fills the parts of a date field one by one. */
  async stroke(key, code, windowsVirtualKeyCode, text) {
    await this.send('Input.dispatchKeyEvent', { type: text ? 'keyDown' : 'rawKeyDown', key, code, windowsVirtualKeyCode, text });
    await this.send('Input.dispatchKeyEvent', { type: 'keyUp', key, code, windowsVirtualKeyCode });
  }
  async digits(typed) { for (const digit of typed) await this.stroke(digit, `Digit${digit}`, 48 + Number(digit), digit); }
  /** The focus on one part of the date field: "0" is the first, and the order is the one of the language of the browser. */
  async onPart(index) {
    await this.run(`(() => { const field = document.querySelector('#return-date'); field.blur(); field.focus(); })()`);
    for (let i = 0; i < index; i += 1) await this.stroke('ArrowRight', 'ArrowRight', 39);
  }
  /** Holds the requests, or the answers, of an address; "held" is the one stopped. */
  async holds(path, requestStage = 'Request') { this.held = undefined; await this.send('Fetch.enable', { patterns: [{ urlPattern: `${API[0]}${path}`, requestStage }] }); }
  /** The answer is lost after the API did the work. */
  async cut() {
    const { responseStatusCode } = await until('the answer held', async () => this.held, 45);
    await this.send('Fetch.failRequest', { requestId: this.held.requestId, errorReason: 'ConnectionReset' });
    await this.send('Fetch.disable');
    return responseStatusCode;
  }
  async list() {
    await this.press('Rent');
    await until('Rent', async () => (await this.url()) === '/rent');
    await this.press('My rentals');
    await until('My rentals', async () => (await this.url()) === '/rentals');
    await this.shows('Open this rental');
  }
  /** By the menu and the list, as a person, to the return of the newest rental. */
  async toReturn() {
    await this.list();
    await this.press('Open this rental');
    await this.shows('Expected end');
    await until('the rental', async () => (await this.said('h1'))[0] === 'Your rental');
    await this.press('Return this motorcycle');
    await this.shows('See the amount');
  }
  /** Asks the amount of the date of the field, or of this one. */
  async amount(date) {
    if (date !== undefined) await this.setDate(date);
    await this.press('See the amount');
    await this.shows('Days used');
  }
  async toConfirm(date) {
    await this.amount(date);
    await this.press('Return this motorcycle');
    await this.shows('It cannot be undone');
  }
  async confirm() { await this.press('Confirm the return'); }
  async chooseMotorcycle(plate) {
    await this.list();
    await this.press('Rent');
    await this.shows(plate);
    await this.run(`[...document.querySelectorAll('.cards button')].find((b) => b.getAttribute('aria-label').endsWith(${JSON.stringify(plate)})).click()`);
    await this.shows('Check and confirm');
  }
}

/** The whole page at the four widths, and what does not fit or is too small to press. */
async function picture(tab, name) {
  if (pictures) mkdirSync(pictures, { recursive: true });
  for (const width of [1100, 550, 390, 320]) {
    const size = (height) => tab.send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: false });
    await size(500);
    await size(await tab.run('Math.max(500, document.documentElement.scrollHeight)'));
    layouts.push({ name, width, ...(await tab.run(`({ overflow: document.documentElement.scrollWidth - document.documentElement.clientWidth,
      small: [...document.querySelectorAll('button, a, input, label.plan')].filter((el) => !el.closest('.message p') && el.type !== 'radio' && el.getBoundingClientRect().height < 44).map((el) => el.textContent.trim() || el.id) })`)) });
    if (pictures && (width === 1100 || width === 390)) await tab.savePicture(join(pictures, `37-${name}-${width}.png`));
  }
  await tab.send('Emulation.clearDeviceMetricsOverride');
  // the page is laid out again before the next click reads where a button is
  await sleep(300);
}

async function prototypePictures() {
  if (!ofPrototype) return;
  mkdirSync(ofPrototype, { recursive: true });
  const tab = await Tab.open(await browser.person());
  const base = pathToFileURL(resolve(import.meta.dirname, '../../../prototype/index.html')).href;
  for (const name of ['return-form', 'return-early', 'return-confirm', 'return-done', 'return-not-active', 'return-before-today', 'return-no-date', 'return-error', 'return-no-answer', 'return-still-running', 'rental-completed', 'rentals-list']) {
    for (const width of [1100, 390]) {
      await tab.send('Emulation.setDeviceMetricsOverride', { width, height: 900, deviceScaleFactor: 1, mobile: false });
      await tab.send('Page.navigate', { url: 'about:blank' });
      await tab.send('Page.navigate', { url: `${base}#${name}` });
      await sleep(700);
      await tab.savePicture(join(ofPrototype, `${name}-${width}.png`));
    }
  }
}

/** Each row of the amount against the field of the answer that the page heard. */
async function amounts(tab, what) {
  const { data } = await tab.answered('/api/rentals/{id}/simulate-return');
  const expected = [`Return date${long(data.returnDate)}`, `Days used${data.totalDays}`, `Days charged${money(data.baseAmount)}`, `Penalty${money(data.penaltyAmount)}`, `Extra days${money(data.additionalAmount)}`, `Final amount${money(data.finalAmount)}`];
  const facts = await tab.facts();
  check(`R1 ${what}: each row equals the field of the answer, and so does the sentence`, JSON.stringify(facts) === JSON.stringify(expected) && (await tab.said('p.said'))[0] === data.message, { facts, sentence: data.message });
  return data;
}

/** The refusal on the screen, next to what the API answers the script for the same request. */
async function refused(tab, what, id, operation, date, ways) {
  await until(`the refusal of ${what}`, async () => JSON.stringify(await tab.actions()) === JSON.stringify(ways) && (await tab.alerts()).length === 1);
  const before = sql(`select row_to_json(r) from "Rentals" r where "Id" = '${id}'`);
  const answer = await api('driver', 'POST', `/rentals/${id}/${operation}`, date ? { returnDate: date } : {}, operation === 'return' ? randomUUID() : undefined);
  const screen = await tab.alerts();
  check(`R3 ${what}: the sentence of the API, and the rental is not changed`, screen[0] === sentenceOf(answer) && sql(`select row_to_json(r) from "Rentals" r where "Id" = '${id}'`) === before, { screen, api: `${answer.status} ${sentenceOf(answer)}`, ways });
}

async function checks() {
  const file = join(stack, 'docker-compose.yml');
  writeFileSync(file, readFileSync(file, 'utf8').replace(/^( +)Swagger__Enabled: "true"$/m, '$&\n$1RateLimit__PermitsPerMinute: "1000"'));
  start('api', 'keycloak', 'web');
  await prototypePictures();
  for (const plate of ['ABC1D23', 'DEF4G56', 'XYZ9K87', 'BRA2E19']) await motorcycle(plate);
  const me = await register('driver', '12345678000195', '12345678901');
  await secondPerson();
  await register('second', '11222333000181', '98765432109');
  const d = await Tab.open(await browser.person());
  await d.signIn('driver');
  /** A new active rental of the driver that started three days ago, so that today is in it. */
  let today;
  async function fresh(days = 7, plate = 'ABC1D23') {
    clean(me);
    const made = await rent('driver', plate, `Days${days}`);
    today = plus(made.startDate, -1);
    move(made.id, plus(today, -3), days);
    return { id: made.id, start: plus(today, -3), end: plus(today, -3 + days) };
  }

  console.log('\nR1. Each amount on the screen against the answer of the network');
  let r = await fresh();
  await d.toReturn();
  check('R1 the date is filled with today (D299)', (await d.date()) === today, { date: await d.date(), today });
  await picture(d, 'return-form');
  await d.amount(); await amounts(d, 'early');
  await picture(d, 'return-early');
  for (const [what, date] of [['on the expected day', r.end], ['late', plus(r.end, 2)], ['on the first day', r.start]]) {
    await d.amount(date); await amounts(d, what);
  }
  r = await fresh(30);
  await d.toReturn(); await d.amount(); const free = await amounts(d, 'a plan with no penalty');
  check('R1 no penalty in the plan of 30 days', free.penaltyAmount === 0, free.message);

  console.log('\nR10. The date typed with the keys (found by the review)');
  r = await fresh();
  await d.toReturn();
  const { language, order } = await d.run(`({ language: navigator.language, order: new Intl.DateTimeFormat(navigator.language, { year: 'numeric', month: '2-digit', day: '2-digit' }).formatToParts(new Date()).filter((p) => p.type !== 'literal').map((p) => p.type) })`);
  await d.onPart(0);
  await d.digits(order.map((part) => ({ day: '01', month: '05', year: '2027' })[part]).join(''));
  check('R10 "01052027" in the order of the language is 1 May 2027', (await d.date()) === '2027-05-01', { language, order, value: await d.date() });
  d.posts.length = 0;
  await d.amount();
  const simulated = (await d.answered('/api/rentals/{id}/simulate-return')).data.returnDate.slice(0, 10);
  await d.press('Return this motorcycle'); await d.shows('It cannot be undone');
  const typedQuestion = (await d.said('p.question'))[0];
  check('R10 the date simulated and the one of the confirmation are the one typed', d.posts[0].body === '{"returnDate":"2027-05-01"}' && simulated === '2027-05-01' && typedQuestion.startsWith('Return on 1 May 2027 '), { sent: d.posts[0].body, simulated, typedQuestion });
  await d.press('Go back'); await d.shows('Days charged');
  check('R10 the field made anew has the date typed', (await d.date()) === '2027-05-01', await d.date());
  await d.onPart(order.indexOf('day'));
  await d.digits('05');
  // the page draws after the event: the amounts are waited for
  await until('the amounts to go', async () => (await d.facts()).length === 0);
  check('R10 "05" on the day changes only the day, and the amounts go', (await d.date()) === '2027-05-05', await d.date());
  await d.onPart(order.indexOf('day'));
  await d.stroke('Backspace', 'Backspace', 8);
  const erased = await d.date();
  await d.digits('07');
  check('R10 Backspace erases the part only: the day typed after it completes the same month and year', erased === '' && (await d.date()) === '2027-05-07', { erased, then: await d.date() });

  console.log('\nR2. Confirm');
  r = await fresh();
  await d.toReturn(); await d.toConfirm();
  const asked = await d.said('p.question');
  await picture(d, 'return-confirm');
  const simulations = d.posts.length;
  await d.press('Go back'); await d.shows('Days charged');
  check('R2 "Go back" shows the same amount, with no new request', d.posts.length === simulations && (await d.facts()).length === 6, await d.facts());
  await d.press('Return this motorcycle'); await d.shows('It cannot be undone');
  d.posts.length = 0;
  await d.confirm(); await d.shows('Returned.');
  await picture(d, 'return-done');
  const [row] = rentals(me);
  check('R2 Completed in the database, on the day, with the amount shown', row.Status === 'Completed' && row.ReturnDate.startsWith(today) && (await d.said('[role=status] p'))[0] === `Returned. ${money(row.FinalAmount)}` && asked[0] === `Return on ${long(today)} for ${money(row.FinalAmount)}? It cannot be undone` && d.posts.length === 1, { asked, status: row.Status, final: row.FinalAmount, sent: d.posts.length });
  await d.press('See the rental'); await d.shows('Back to my rentals');
  check('R2 its screen says Completed, with the day, the penalty and the extra days', (await d.said('.bike p'))[0] === 'Model ACompleted' && JSON.stringify((await d.facts()).slice(3)) === JSON.stringify([`Returned${long(today)}`, `Penalty${money(row.PenaltyAmount)}`, `Extra days${money(row.AdditionalAmount)}`, `Charged${money(row.FinalAmount)}`]), await d.facts());
  await picture(d, 'rental-completed');
  await d.list();
  check('R2 the list says Completed, and its card opens it (D303)', (await d.said('.rental .bike p'))[0] === 'Model ACompleted' && (await d.said('.rental a'))[0] === 'Open this rental', await d.said('.rental .facts'));
  await picture(d, 'rentals');
  await d.press('Rent'); await d.shows('2. Motorcycle');
  check('R2 the motorcycle is in the available list again', (await d.said('.cards .plate')).includes('ABC1D23'), await d.said('.cards .plate'));

  console.log('\nR3. Each refusal, caused for real');
  r = await fresh();
  await d.toReturn();
  for (const [what, date] of [['no date', ''], ['before the start', plus(r.start, -1)], ['too far ahead', '9999-12-31']]) {
    await d.setDate(date); await d.press('See the amount');
    await refused(d, `a simulation, ${what}`, r.id, 'simulate-return', date, ['See the amount']);
    if (what === 'no date') await picture(d, 'return-no-date');
  }
  for (const [what, date, moved] of [['before today', plus(today, -1)], ['after the expected end', plus(r.end, 1)], ['before the start, moved after the amount was seen', today, plus(today, 1)]]) {
    await d.toConfirm(date);
    if (moved) move(r.id, moved);
    await d.confirm();
    await refused(d, `a return, ${what}`, r.id, 'return', date, ['Choose the date again']);
    if (what === 'before today') await picture(d, 'return-before-today');
    await d.press('Choose the date again'); await d.shows('See the amount');
    check(`R3 ${what}: the form has the date that was typed, with the focus on it`, (await d.date()) === date && (await until('the focus', async () => (await d.run('document.activeElement.id')) === 'return-date')), await d.date());
    if (moved) move(r.id, r.start);
  }
  await d.amount(today);
  await api('driver', 'POST', `/rentals/${r.id}/return`, { returnDate: today }, randomUUID());
  await d.press('Return this motorcycle'); await d.shows('It cannot be undone'); await d.confirm(); await d.shows(NOT_ACTIVE);
  check('R3 returned elsewhere: "Rental is not active" at the confirmation', JSON.stringify(await d.actions()) === JSON.stringify(['See the rental']) && (await d.said('p.ended'))[0] === 'It was already returned.', await d.alerts());
  await picture(d, 'return-not-active');
  r = await fresh();
  await d.toReturn();
  await api('driver', 'POST', `/rentals/${r.id}/return`, { returnDate: today }, randomUUID());
  await d.press('See the amount'); await d.shows(NOT_ACTIVE);
  check('R3 returned elsewhere: "Rental is not active" at the simulation', JSON.stringify(await d.actions()) === JSON.stringify(['See the rental']), await d.alerts());
  d.posts.length = 0;
  await d.go(`/rentals/${r.id}/return`); await d.shows(NOT_ACTIVE, 60);
  check('R3 by the address of a returned rental: no request to return', d.posts.length === 0, d.posts.length);

  console.log('\nR4. The answer is cut after the return was stored');
  r = await fresh();
  await d.toReturn(); await d.toConfirm();
  await d.holds('/api/rentals/*/return', 'Response'); d.posts.length = 0;
  await d.confirm();
  const status = await d.cut();
  await d.shows(NO_ANSWER);
  await picture(d, 'return-no-answer');
  const stored = rentals(me)[0];
  check('R4 no answer, with the return stored', status === 200 && stored.Status === 'Completed', { status });
  await d.press('Try again'); await d.shows('Returned.');
  const [one, two] = d.sent('/api/rentals/{id}/return');
  check('R4 the first answer, one return, the same key and date', one.key === two.key && one.body === two.body && rentals(me)[0].UpdatedAt === stored.UpdatedAt && (await d.said('[role=status] p'))[0] === `Returned. ${money(stored.FinalAmount)}`, { sameKey: one.key === two.key, body: two.body });

  console.log('\nR5. The database stops, then the confirmation (PA-102)');
  r = await fresh();
  await d.toReturn(); await d.toConfirm();
  run('docker', ['stop', 'i28_db']);
  d.posts.length = 0; d.calls.length = 0;
  await d.confirm(); await d.shows(FAILED, 45);
  await picture(d, 'return-500');
  check('R5 the 500 with its sentence, the date and the amount, and nothing about what was stored', (await d.facts()).length === 3 && d.calls.some((call) => call.endsWith(' 500')) && !(await d.text()).includes('Nothing was'), { alerts: await d.alerts(), facts: await d.facts(), calls: d.calls.map((call) => call.replace(/[0-9a-f-]{36}/, '{id}')) });
  run('docker', ['start', 'i28_db']);
  await until('the database and the API', async () => (await api('driver', 'GET', '/drivers/me')).status === 200, 60);
  await d.press('Try again'); await d.shows('Returned.');
  const tries = d.sent('/api/rentals/{id}/return');
  check('R5 then one return, with the same key', tries.length === 2 && tries[0].key === tries[1].key && rentals(me)[0].Status === 'Completed', { sent: tries.length });

  console.log('\nR6. The first request held in the database and its answer cut');
  r = await fresh();
  await d.toReturn(); await d.toConfirm();
  sql(`create function slow_return() returns trigger language plpgsql as $$ begin perform pg_sleep(14); return new; end $$; create trigger slow before update on "Rentals" for each row execute function slow_return()`);
  await d.holds('/api/rentals/*/return'); d.posts.length = 0;
  await d.confirm();
  const first = await until('the request held', async () => d.held);
  // the API receives it from the script, as the page wrote it, and the page is told that the connection was lost
  const lost = api('driver', 'POST', `/rentals/${r.id}/return`, JSON.parse(first.request.postData), first.request.headers['Idempotency-Key']);
  await sleep(1000);
  await d.cut();
  await d.shows(NO_ANSWER);
  d.posts.length = 0;
  await d.press('Try again'); await d.shows(STILL);
  await picture(d, 'return-still-running');
  await d.shows('Returned.', 45);
  const between = d.posts.slice(1).map((post, i) => post.at - d.posts[i].at);
  check('R6 repeats 3 seconds apart, then returned with nothing pressed, one key', (await lost).status === 200 && between.length >= 2 && between.every((ms) => ms >= 2900 && ms < 4500) && new Set(d.posts.map((post) => post.key)).size === 1 && rentals(me)[0].Status === 'Completed', { between });
  sql('drop trigger slow on "Rentals"; drop function slow_return()');

  console.log('\nR6. A claim with no answer, as a process that died leaves it (FT-104)');
  r = await fresh();
  await d.toReturn(); await d.toConfirm();
  await d.holds('/api/rentals/*/return', 'Response'); d.posts.length = 0;
  await d.confirm(); await d.cut(); await d.shows(NO_ANSWER);
  sql(`update "IdempotencyKeys" set "Status" = null, "ContentType" = null, "Location" = null, "Body" = null, "ExpiresAt" = now() + interval '60 seconds' where "Key" like '%${d.posts[0].key}%'`);
  const from = Date.now();
  await d.press('Try again'); await d.shows(STILL);
  await d.shows(NOT_ACTIVE, 100);
  const seconds = Math.round((Date.now() - from) / 1000);
  check('R6 still running for the 60 seconds, then "Rental is not active", one return', seconds >= 55 && seconds <= 70 && rentals(me)[0].Status === 'Completed', { seconds, sent: d.posts.length });

  console.log('\nR7. Scenario 14, from end to end (D302)');
  for (const returnLost of [false, true]) {
    const what = returnLost ? 'the answer of the return lost too' : 'the return answered';
    clean(me);
    await d.press('Rent'); await d.press('My rentals'); await d.shows('You have no rental yet');
    await d.press('Rent'); await d.shows('2. Motorcycle');
    await d.run(`[...document.querySelectorAll('.cards button')].find((b) => b.getAttribute('aria-label').endsWith('ABC1D23')).click()`);
    await d.shows('Check and confirm');
    await d.holds('/api/rentals', 'Response'); d.posts.length = 0;
    await d.press('Confirm the rental'); await d.cut(); await d.shows('you will not rent twice');
    await d.toReturn();
    await d.toConfirm();
    if (returnLost) {
      await d.holds('/api/rentals/*/return', 'Response');
      await d.confirm(); await d.cut(); await d.shows(NO_ANSWER);
    } else {
      await d.confirm(); await d.shows('Returned.');
    }
    await d.press('Rent'); await d.shows('2. Motorcycle');
    check(`R7 ${what}: the list no longer says that there may be a rental`, (await d.said('.unsure')).length === 0, await d.said('.unsure'));
    await d.run(`[...document.querySelectorAll('.cards button')].find((b) => b.getAttribute('aria-label').endsWith('ABC1D23')).click()`);
    await d.shows('Check and confirm');
    await d.press('Confirm the rental'); await d.shows('Rented. It starts tomorrow');
    const sent = d.sent('/api/rentals');
    const rows = rentals(me);
    check(`R7 ${what}: the same again has another key, and a second rental is stored`, sent.length === 2 && sent[0].body === sent[1].body && sent[0].key !== sent[1].key && rows.length === 2 && rows[0].Status === 'Completed' && rows[1].Status === 'Active', { rows: rows.map((x) => x.Status), sameBody: sent[0].body === sent[1]?.body, sameKey: sent[0].key === sent[1]?.key });
  }

  console.log('\nR3. A failed simulation');
  r = await fresh();
  await d.toReturn();
  run('docker', ['stop', 'i28_db']);
  await d.press('See the amount'); await d.shows('Nothing was stored', 45);
  await picture(d, 'return-error');
  check('R3 a failed simulation says that nothing was stored', (await d.alerts())[0] === FAILED && JSON.stringify(await d.actions()) === JSON.stringify(['Try again']), await d.alerts());
  run('docker', ['start', 'i28_db']);
  await until('the database and the API', async () => (await api('driver', 'GET', '/drivers/me')).status === 200, 60);
  await d.press('Try again'); await d.shows('Days used');

  console.log('\nR9. The keyboard alone from the rental to the return');
  r = await fresh();
  const k = await Tab.open(await browser.person());
  const invisible = [];
  const here = () => k.run('(() => { const el = document.activeElement; return { tag: el.tagName, name: el.textContent.trim(), ring: getComputedStyle(el).outlineStyle !== "none" }; })()');
  async function tabTo(name) {
    for (let i = 0; i < 40; i += 1) {
      await k.key('Tab');
      const at = await here();
      if (at.name === name) { if (!at.ring) invisible.push(name); return; }
    }
    throw new Error(`Tab does not reach "${name}"`);
  }
  const title = () => until('the focus on the title', async () => (await here()).tag === 'H1' && here());
  await k.go('/'); await k.shows('Sign in to choose');
  await tabTo('Sign in'); await k.key('Enter'); await k.type('driver'); await k.shows('My rentals');
  await tabTo('My rentals'); await k.key('Enter'); await k.shows('Open this rental');
  await tabTo('Open this rental'); await k.key('Enter'); await k.shows('Return this motorcycle');
  await tabTo('Return this motorcycle'); await k.key('Enter'); await k.shows('See the amount');
  await title();
  await tabTo('See the amount'); await k.key('Enter'); await k.shows('Days used');
  await title();
  await tabTo('Return this motorcycle'); await k.key('Enter'); await k.shows('It cannot be undone');
  await title();
  await tabTo('Confirm the return'); await k.key('Enter'); await k.shows('Returned.');
  const done = await title();
  await tabTo('See the rental'); await k.key('Enter'); await k.shows('Back to my rentals');
  check('R9 the path is completed, the focus visible at every stop and on the title of each state', invisible.length === 0 && rentals(me)[0].Status === 'Completed', { invisible, done: done.name });

  console.log('\nR8. The four widths');
  check('R8 no horizontal scroll, and what is pressed has 44 pixels', layouts.every((l) => l.overflow <= 0 && l.small.length === 0), layouts.filter((l) => l.overflow > 0 || l.small.length));
  console.log(`     measured: ${layouts.length} times, on ${[...new Set(layouts.map((l) => l.name))].join(', ')}`);

  console.log('\nR9. The console of every tab, in every step');
  browser.checkConsole();
  const page = (await fetch(PAGE)).headers.get('content-security-policy');
  const byCurl = execFileSync('curl', ['-sSI', PAGE], { encoding: 'utf8' }).match(/^content-security-policy: (.*)$/im)?.[1].trim();
  check('R9 the policy that curl receives is the one of the server', page === byCurl, byCurl);
  // an antivirus that reads the traffic of the browser adds its own address to the policy: without it, the same directives
  const own = (policy) => policy.replace(/ (http|ws):\/\/[\w.-]*kaspersky-labs\.com/g, '').split(';').map((d) => d.trim()).filter((d) => d && d !== 'frame-src').sort().join('; ');
  check('R9 the policy that the browser received has the same directives, but for the address of the antivirus', own(d.policy) === own(page), own(d.policy));
}

let stopped;
try { await checks(); } catch (error) { stopped = error; }
process.exit(await browser.close(stopped));
