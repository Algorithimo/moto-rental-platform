// N1 to N7 of the plan of #34: the notifications in a real browser, with the API and the worker of the disposable copy.
//   folder=$(bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh make)
//   node docs/milestone-2/034-admin-notifications/evidence/browser.mjs "$(cygpath -m "$folder")" [pictures] [pictures of the prototype]
//   bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh remove "$folder"
// It takes about two minutes after the images. The copy gets a higher limit of requests, for the motorcycles stored at once.
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { setTimeout as sleep } from 'node:timers/promises';

import { API, check, localCopy, openBrowser, until } from '../../../tools/local-browser.mjs';

const [copy, pictures, ofPrototype] = process.argv.slice(2);
if (!copy) throw new Error('usage: node browser.mjs <folder of the copy> [folder of the pictures] [folder of the prototype ones]');
const { stack, secret, run, start, token } = localCopy(copy);
const browser = await openBrowser();
browser.knows(secret);
const LIST = 'GET /api/admin/notifications';

/** The whole page at the two widths, at twice the pixels, for a person to read. */
async function pictureOf(tab, folder, name) {
  if (!folder) return;
  mkdirSync(folder, { recursive: true });
  for (const width of [1100, 390]) {
    const size = (height) => tab.send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 2, mobile: false });
    await size(500);
    await size(await tab.run('Math.max(500, document.documentElement.scrollHeight)'));
    await tab.savePicture(join(folder, `34-${name}-${width}.png`));
  }
  await tab.send('Emulation.clearDeviceMetricsOverride');
}

class Tab extends browser.Tab {
  /** Requests held by the browser, when asked. */
  heard(method, params) {
    if (method === 'Fetch.requestPaused') { if (params.request.method === 'OPTIONS') void this.send('Fetch.continueRequest', { requestId: params.requestId }); else this.held = params; return; }
    super.heard(method, params);
  }
  settled() { return until('the screen at rest', () => this.run('!document.querySelector(".message.busy")')); }
  /** The refresh of the browser: the tokens are in memory, so the page signs in again by the session of the provider. */
  async refresh() {
    await this.run('window.before = true');
    await this.send('Page.reload');
    await until('the page read again', () => this.run('!window.before && Boolean(document.querySelector("app-notification-list")) && !document.querySelector(".message.busy")'), 40);
  }
  async register(typed) {
    await this.shows('ABC1234 or ABC1D23');
    for (const [id, value] of Object.entries(typed)) {
      await this.run(`document.querySelector('#${id}').focus()`);
      await this.send('Input.insertText', { text: value });
    }
    await this.press('Register');
    await this.shows(`Motorcycle ${typed.plate} registered`);
    await this.settled();
  }
  plates() { return this.run('[...document.querySelectorAll("tbody .plate")].map((plate) => plate.textContent)'); }
  rows() { return this.run('[...document.querySelectorAll("tbody tr")].map((row) => [...row.children].map((cell) => cell.textContent.trim()))'); }
  pager() { return this.run('document.querySelector(".pager p")?.textContent.trim()'); }
  /** The width left over, and the lines of the buttons of the pager: one when they are side by side. */
  layout() { return this.run('JSON.stringify({ overflow: document.documentElement.scrollWidth - document.documentElement.clientWidth, pagerLines: new Set([...document.querySelectorAll("nav.pager button")].map((b) => Math.round(b.getBoundingClientRect().top))).size })'); }
}

const sql = (query) => run('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'postgres', '-d', 'motorcycle_rental_dev', '-tAc', query]).trim();
async function api(method, path, body) {
  const answer = await fetch(`${API[0]}/api/admin/${path}`, { method, headers: { authorization: `Bearer ${await token('admin')}`, 'content-type': 'application/json' }, body: body && JSON.stringify(body) });
  return { status: answer.status, body: await answer.json() };
}
const stored = async () => (await api('GET', 'notifications')).body.data;
const notified = (total) => until(`${total} notifications`, async () => (await stored()).total === total, 60);
/** As the screen writes it: the clock of the machine, which is the one of the browser. */
const shown = (instant) => { const at = new Date(instant); const two = (n) => String(n).padStart(2, '0'); return `${at.getDate()} ${at.toLocaleString('en-US', { month: 'long' })} ${at.getFullYear()}, ${two(at.getHours())}:${two(at.getMinutes())}`; };
const motorcycle = (identifier, plate, year = 2024) => ({ identifier, year: String(year), model: 'Model C', plate });

async function checks() {
  const file = join(stack, 'docker-compose.yml');
  const compose = readFileSync(file, 'utf8');
  if (!compose.includes('RateLimit__')) writeFileSync(file, compose.replace(/^( +)Swagger__Enabled: "true"$/m, '$&\n$1RateLimit__PermitsPerMinute: "1000"'));
  start('api', 'worker', 'keycloak', 'web');

  console.log('\nN1. Nothing stored');
  const a = await Tab.open(await browser.person());
  await a.signIn('admin');
  await a.send('Fetch.enable', { patterns: [{ urlPattern: `${API[0]}/api/admin/notifications*`, requestStage: 'Request' }] });
  await a.press('Notifications'); await a.shows('Loading the notifications'); await until('the read held', async () => a.held);
  await pictureOf(a, pictures, 'loading');
  await a.send('Fetch.continueRequest', { requestId: a.held.requestId }); await a.send('Fetch.disable');
  await a.shows('No notification yet');
  check('UT-025', sql('select count(*) from "MotorcycleEvents"') === '0' && (await a.run('Boolean(document.querySelector(".nothing a[href=\'/motorcycles/new\']"))')), await a.text());
  await pictureOf(a, pictures, 'empty');

  console.log('\nN2. A motorcycle of 2024, registered by the screen while the worker is stopped');
  run('docker', ['compose', 'stop', 'worker']);
  await a.press('Register a motorcycle'); await a.register(motorcycle('MOTO-006', 'JKL1234'));
  await a.press('See the notifications'); await a.shows('No notification yet');
  run('docker', ['compose', 'start', 'worker']);
  await notified(1);
  await sleep(3000);
  check('nothing arrives by itself', (await a.text()).includes('No notification yet'), 'stored by the worker, and the screen still says none');
  a.calls.length = 0;
  await a.refresh();
  const [first] = (await stored()).items;
  check('after a refresh it is listed (criterion 1)', JSON.stringify(await a.rows()) === JSON.stringify([[shown(first.storedAt), 'JKL1234', 'MOTO-006', 'Model C', '2024']]) && (await a.url()) === '/notifications', { rows: await a.rows(), storedAt: first.storedAt, calls: a.calls.filter((call) => call.startsWith(LIST)) });

  console.log('\nN3. Another year, then 2024 again');
  await a.press('Motorcycles'); await a.shows('Page 1 of 1'); await a.press('Register a motorcycle'); await a.register(motorcycle('MOTO-900', 'OTH2R25', 2025));
  await a.press('Register a motorcycle'); await a.register(motorcycle('MOTO-007', 'MNO5P67'));
  // the worker takes the events in order: when the one of 2024 is stored, the one of 2025 was handled
  await notified(2);
  await a.press('See the notifications'); await a.settled(); await a.refresh();
  check('newest first, and none for the one of 2025 (FT-028)', JSON.stringify(await a.plates()) === '["MNO5P67","JKL1234"]' && (await a.pager()) === 'Page 1 of 1, 2 notifications', { plates: await a.plates(), pager: await a.pager() });
  await pictureOf(a, pictures, 'list');

  console.log('\nN4. 22 more stored by the API: pages');
  for (let i = 0; i < 22; i += 1) await api('POST', 'motorcycles', { identifier: `MOTO-${100 + i}`, year: 2024, model: 'Model B', plate: `ABC1${String.fromCharCode(65 + i)}23` });
  await notified(24);
  await a.refresh();
  const expected = [...(await stored()).items, ...(await api('GET', 'notifications?page=2')).body.data.items];
  check('20 of 24, in the order of the API', (await a.pager()) === 'Page 1 of 2, 24 notifications' && JSON.stringify(await a.plates()) === JSON.stringify(expected.slice(0, 20).map(({ plate }) => plate)), await a.pager());
  check('the order is newest first', expected.every((item, i) => i === 0 || Date.parse(item.storedAt) <= Date.parse(expected[i - 1].storedAt)), `${expected.length} of the API`);
  await pictureOf(a, pictures, 'page-1');
  await a.press('Next'); await a.shows('Page 2 of 2');
  check('the other 4', JSON.stringify(await a.plates()) === JSON.stringify(expected.slice(20).map(({ plate }) => plate)), await a.plates());
  await pictureOf(a, pictures, 'page-2');
  await a.press('Previous'); await a.shows('Page 1 of 2');

  console.log('\nN5. The kept event of the newest cannot be read (D258)');
  sql(`update "MotorcycleEvents" set "EventData" = '[]' where "Id" = '${expected[0].id}'`);
  await a.refresh();
  const unread = (await stored()).items[0];
  check('the API answers no identifier, model and plate', unread.identifier === null && unread.model === null && unread.plate === null, unread);
  check('the row says it', JSON.stringify((await a.rows())[0]) === JSON.stringify([shown(unread.storedAt), 'Not available', 'Not available', 'Not available', '2024']), (await a.rows())[0]);
  await pictureOf(a, pictures, 'not-available');

  console.log('\nN6. The fleet, whose pager moved; then the database stops');
  await a.press('Motorcycles'); await a.shows('Page 1 of 2');
  await a.press('Next'); await a.shows('Page 2 of 2');
  check('the fleet turns its pages, the buttons on one line', (await a.pager()) === 'Page 2 of 2, 25 motorcycles' && (await a.layout()) === '{"overflow":0,"pagerLines":1}', { pager: await a.pager(), layout: await a.layout() });
  await pictureOf(a, pictures, 'fleet-page-2');
  await a.press('Previous'); await a.shows('Page 1 of 2');
  run('docker', ['stop', 'i28_db']);
  a.calls.length = 0;
  await a.press('Notifications');
  await until('the error', () => a.run('Boolean(document.querySelector("[role=alert]"))'), 45);
  check('UT-027: the sentence of the API, of a 500', (await a.text()).includes('An error occurred while processing your request Try again') && a.calls.includes(`${LIST} 500`), { text: await a.text(), calls: a.calls });
  await pictureOf(a, pictures, 'error');
  run('docker', ['start', 'i28_db']);
  await until('the database and the API', async () => (await api('GET', 'notifications')).status === 200, 60);
  await a.press('Try again'); await a.shows('Page 1 of 2, 24 notifications');
  check('started again, "Try again" reads the list', (await a.plates()).length === 19, `${(await a.plates()).length} plates and one "Not available"`);

  console.log('\nN7. The driver at /notifications');
  const d = await Tab.open(await browser.person());
  await d.signIn('driver'); await d.go('/notifications'); await d.shows('may not open this page');
  check('refused, with nothing of the list', await d.run('!document.querySelector("table, nav")'), await d.text());

  console.log('\nThe console of every tab, in every step');
  browser.checkConsole();

  if (ofPrototype) await prototype();
}

/** The same states of the prototype, without its bar and its notes, to be read beside the ones above. */
async function prototype() {
  const tab = await Tab.open(await browser.person());
  const page = pathToFileURL(resolve('docs/prototype/index.html')).href;
  for (const state of ['notifications-loading', 'notifications-empty', 'notifications-list', 'notifications-error']) {
    await tab.go('about:blank'); await tab.go(`${page}#${state}`); await sleep(700);
    await tab.run('for (const id of ["bar", "notes"]) document.getElementById(id)?.remove()');
    await pictureOf(tab, ofPrototype, `prototype-${state}`);
  }
}

let stopped;
try { await checks(); } catch (error) { stopped = error; }
process.exit(await browser.close(stopped));
