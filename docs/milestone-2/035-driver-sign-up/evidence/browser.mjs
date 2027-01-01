// B1 to B16 of the plan of #35: the sign-up, the photo and the registration of a driver in a real browser, with the API, the
// database and the storage emulator of the disposable copy.
//   folder=$(bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh make)
//   node docs/milestone-2/035-driver-sign-up/evidence/browser.mjs "$(cygpath -m "$folder")" [pictures] [pictures of the prototype]
//   bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh remove "$folder"
// It takes about six minutes after the images. The copy gets a higher limit of requests and a storage key made by this run,
// so that the storage is asked directly with no ".env" read. The photos are made here and none is kept.
import { createHash, createHmac, randomBytes } from 'node:crypto';
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { setTimeout as sleep } from 'node:timers/promises';

import { API, check, localCopy, openBrowser, until } from '../../../tools/local-browser.mjs';

const [copy, pictures, ofPrototype] = process.argv.slice(2);
if (!copy) throw new Error('usage: node browser.mjs <folder of the copy> [folder of the pictures] [folder of the prototype ones]');
const { stack, secret, run, admin, start, token } = localCopy(copy);
const browser = await openBrowser();
browser.knows(secret);

// ---- The photos, made here ----
const MB5 = 5 * 1024 * 1024;
const photos = mkdtempSync(join(tmpdir(), 'photos-35-'));
const HEADS = { png: [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a], jpg: [0xff, 0xd8, 0xff, 0xe0], gif: [...Buffer.from('GIF89a')] };
function photo(name, size = 1_258_291, head = HEADS[name.split('.').pop()]) {
  const bytes = Buffer.alloc(size);
  Buffer.from(head).copy(bytes);
  // two photos of one size are not the same bytes
  bytes.write(name, 16);
  const path = join(photos, name);
  writeFileSync(path, bytes);
  return { path, name, bytes };
}
const hash = (bytes) => createHash('sha256').update(bytes).digest('hex').slice(0, 16);

// ---- The storage, asked directly ----
const storageKey = randomBytes(64).toString('base64');
async function storage(blob, query = {}) {
  const path = `/motorental/licence-photos${blob ? `/${blob}` : ''}`;
  const headers = { 'x-ms-date': new Date().toUTCString(), 'x-ms-version': '2025-07-05' };
  const signed = Object.entries(headers).map(([name, value]) => `${name}:${value}\n`).join('');
  const resource = `/motorental${path}` + Object.entries(query).sort().map(([name, value]) => `\n${name}:${value}`).join('');
  headers.Authorization = `SharedKey motorental:${createHmac('sha256', Buffer.from(storageKey, 'base64')).update(`GET${'\n'.repeat(12)}${signed}${resource}`, 'utf8').digest('base64')}`;
  const answer = await fetch(`http://127.0.0.1:30000${path}?${new URLSearchParams(query)}`, { headers });
  if (!answer.ok) throw new Error(`the storage answered ${answer.status}`);
  return Buffer.from(await answer.arrayBuffer());
}
const blobsOf = async (id) => [...String(await storage('', { restype: 'container', comp: 'list' })).matchAll(/<Name>([^<]+)<\/Name>/g)].map((m) => m[1]).filter((name) => name.startsWith(`cnh/${id}/`));

// ---- The database and the API ----
const sql = (query) => run('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'postgres', '-d', 'motorcycle_rental_dev', '-tAc', query]).trim();
const rows = () => sql('select row_to_json(d) from "Drivers" d').split('\n').filter(Boolean).map((line) => JSON.parse(line));
const forget = () => sql('delete from "Drivers"');
async function api(method, path, body) {
  const answer = await fetch(`${API[0]}/api/drivers${path}`, {
    method,
    headers: { authorization: `Bearer ${await token('driver')}`, ...(body && !(body instanceof FormData) && { 'content-type': 'application/json' }) },
    body: body && (body instanceof FormData ? body : JSON.stringify(body)),
  });
  return { status: answer.status, body: await answer.json().catch(() => null) };
}
const upload = (id, { name, bytes }) => { const form = new FormData(); form.append('file', new Blob([bytes]), name); return api('POST', `/${id}/cnh-image`, form); };

// ---- The browser ----
const consoleErrors = [];
const layouts = [];
class Tab extends browser.Tab {
  sentPhotos = 0;
  static async open(context) {
    const tab = await super.open(context);
    await tab.send('DOM.enable');
    // the window of the system is not part of the page: the file is given to the field that asked for it
    await tab.send('Page.setInterceptFileChooserDialog', { enabled: true });
    return tab;
  }
  heard(method, params) {
    if (method === 'Fetch.requestPaused') {
      if (params.request.method === 'OPTIONS') void this.send(params.responseStatusCode ? 'Fetch.continueResponse' : 'Fetch.continueRequest', { requestId: params.requestId });
      else this.held = params;
      return;
    }
    if (method === 'Page.fileChooserOpened') this.chooser = params;
    if (method === 'Network.requestWillBeSent' && params.request.method === 'POST' && params.request.url.includes('/cnh-image')) this.sentPhotos += 1;
    if (method === 'Log.entryAdded' && params.entry.level === 'error') consoleErrors.push(params.entry.text);
    super.heard(method, params);
  }
  /** The calls to the API and the provider since the last "calls.length = 0", with the id of the driver left out. */
  called() { return this.calls.filter((call) => !call.includes('.well-known')).map((call) => call.replace(/drivers\/[0-9a-f-]{36}/, 'drivers/{id}')); }
  alerts() { return this.run('[...document.querySelectorAll("[role=alert] p")].map((p) => p.textContent.replace(/\\s+/g, " ").trim())'); }
  fieldErrors() { return this.run('Object.fromEntries([...document.querySelectorAll(".field .error")].map((p) => [p.id.replace("-error", ""), p.textContent.replace(/^! /, "").trim()]))'); }
  typed() { return this.run('Object.fromEntries(new FormData(document.querySelector("form")))'); }
  /** Puts the five values in the form, which is emptied first; the date and the category have no text to insert. */
  async fill({ name = '', cnpj = '', birthDate = '', cnhNumber = '', cnhType = '' }) {
    await until('the form', () => this.run('Boolean(document.querySelector("form"))'));
    await this.run('document.querySelector("form").reset()');
    for (const [id, value] of Object.entries({ name, cnpj, cnhNumber })) {
      if (!value) continue;
      await this.run(`document.querySelector('#${id}').focus()`);
      await this.send('Input.insertText', { text: value });
    }
    await this.run(`document.querySelector('#birthDate').value = ${JSON.stringify(birthDate)}; document.querySelector('#cnhType').value = ${JSON.stringify(cnhType)}`);
  }
  async give(file) {
    await until('the window of the files', async () => this.chooser);
    const { backendNodeId } = this.chooser;
    this.chooser = undefined;
    await this.send('DOM.setFileInputFiles', { backendNodeId, files: [file.path] });
  }
  /** Presses "Choose the photo" or "Choose another" and gives the file. */
  async choose(label, file) {
    await this.press(label);
    await this.give(file);
    await this.shows(file.name);
  }
  /** Holds the requests, or the answers, of an address; "held" is the one stopped. */
  async hold(path, requestStage = 'Request') { this.held = undefined; await this.send('Fetch.enable', { patterns: [{ urlPattern: `${API[0]}${path}`, requestStage }] }); }
  async release() { await this.send('Fetch.continueRequest', { requestId: this.held.requestId }); await this.send('Fetch.disable'); }
  /** The answer is lost after the API did the work. */
  async cut() {
    const { responseStatusCode } = await until('the answer held', async () => this.held);
    await this.send('Fetch.failRequest', { requestId: this.held.requestId, errorReason: 'ConnectionReset' });
    await this.send('Fetch.disable');
    return responseStatusCode;
  }
  /** Bytes a second of what leaves the browser; with none, as fast as the machine. */
  slow(uploadThroughput = -1) { return this.send('Network.emulateNetworkConditions', { offline: false, latency: 0, downloadThroughput: -1, uploadThroughput }); }
  progress() { return this.run('document.querySelector("progress")?.value ?? null'); }
  /** Sends the chosen file and follows the part sent until the screen is at rest. */
  async sendAndFollow(seconds) {
    const values = [];
    const from = Date.now();
    await this.press('Send');
    // the end is what the screen says, and not the absence of the progress, which is also true before the press is drawn
    await until('the photo sent', async () => {
      const value = await this.progress();
      if (value !== null && value !== values.at(-1)) values.push(value);
      return this.run('Boolean(document.querySelector("[role=alert]")) || document.body.innerText.includes("Photo received")');
    }, seconds);
    return { values, seconds: Math.round((Date.now() - from) / 1000) };
  }
}

/** The whole page at the two widths, at twice the pixels, and what does not fit or is too small to press at four. */
async function picture(tab, name) {
  if (!pictures) return;
  mkdirSync(pictures, { recursive: true });
  for (const width of [1100, 550, 390, 320]) {
    const size = (height) => tab.send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 2, mobile: false });
    await size(500);
    await size(await tab.run('Math.max(500, document.documentElement.scrollHeight)'));
    layouts.push({ name, width, ...(await tab.run(`({ overflow: document.documentElement.scrollWidth - document.documentElement.clientWidth,
      small: [...document.querySelectorAll('button, a, input:not([type=file]), select')].filter((el) => !el.closest('.message p') && el.getBoundingClientRect().height < 44).map((el) => el.textContent.trim() || el.id) })`)) });
    if (width === 1100 || width === 390) await tab.savePicture(join(pictures, `35-${name}-${width}.png`));
  }
  await tab.send('Emulation.clearDeviceMetricsOverride');
  // the page is laid out again before the next click reads where a button is
  await sleep(300);
}

const ALREADY = 'You are already registered as a driver';
const NO_ANSWER_SIGNUP = 'No answer arrived. You may be registered already: open My registration before sending again. My registration';
const NO_ANSWER_PHOTO = 'No answer arrived. Send the photo again: it takes the place of the one before';
const FAILED = 'An error occurred while processing your request';
const FORMAT = 'Invalid image format. Only PNG, BMP and JPEG are allowed';
const TOO_LARGE = 'The photo is larger than 5 MB';

const DRIVER = { name: 'Driver One', cnpj: '12.345.678/0001-95', birthDate: '1990-05-15', cnhNumber: '123.456.789-01', cnhType: 'A' };
/** The day of the machine, that many years and days before, as "yyyy-MM-dd". */
const ago = (years, days = 0) => {
  const day = new Date();
  day.setFullYear(day.getFullYear() - years);
  day.setDate(day.getDate() + days);
  return [day.getFullYear(), day.getMonth() + 1, day.getDate()].map((part) => String(part).padStart(2, '0')).join('-');
};
const onlyFilled = (values) => Object.fromEntries(Object.entries(values).filter(([, value]) => value));

async function checks() {
  const file = join(stack, 'docker-compose.yml');
  let compose = readFileSync(file, 'utf8')
    .replace(/^( +)Swagger__Enabled: "true"$/m, '$&\n$1RateLimit__PermitsPerMinute: "1000"')
    .replace(/\$\{STORAGE_KEY(:\?[^}]*)?\}/g, storageKey);
  writeFileSync(file, compose);
  start('api', 'keycloak', 'web');
  const context = await browser.person();
  const a = await Tab.open(context);

  console.log('\nB1. The driver signs in, never registered');
  await a.signIn('driver');
  await a.shows('Only A or AB can rent');
  check('B1 the form, at /registration/sign-up, with no identifier', (await a.url()) === '/registration/sign-up' && !(await a.text()).includes('dentifier'), `${await a.url()}: ${await a.text()}`);
  await picture(a, 'signup-form');
  await a.press('My registration');
  await a.shows('You are not registered as a driver yet');
  check('B1 by the menu, "not registered" with no move by itself (UT-049)', (await a.url()) === '/registration', await a.url());
  await picture(a, 'registration-none');
  await a.press('Sign up');

  console.log('\nB3. Each mistake in the screen, and the same body sent to the API');
  const cases = {
    'nothing typed': {},
    'a name of 2, 13 digits, 17 years, 10 digits': { name: 'ab', cnpj: '1234567800019', birthDate: ago(18, 1), cnhNumber: '1234567890', cnhType: 'A' },
    'a name of 201, equal digits, over 100 years, 12 digits': { name: 'a'.repeat(201), cnpj: '11.111.111/1111-11', birthDate: ago(100, -1), cnhNumber: '123456789012', cnhType: 'B' },
    'a blank name and no category': { ...DRIVER, name: '   ', cnhType: '' },
  };
  for (const [what, values] of Object.entries(cases)) {
    await a.fill(values);
    a.calls.length = 0;
    await a.press('Sign up');
    // the sentences of the case before are still there until the press is drawn
    await sleep(500);
    const screen = await until('the sentences', async () => { const found = await a.fieldErrors(); return Object.keys(found).length && found; });
    const answer = await api('POST', '', onlyFilled(values));
    const ofApi = Object.fromEntries(Object.entries(answer.body.errors ?? {}).map(([name, [sentence]]) => [name, sentence]));
    const sorted = (object) => JSON.stringify(Object.entries(object).sort());
    check(`B3 ${what}: equal, field by field, and no request left the page`, answer.status === 400 && sorted(screen) === sorted(ofApi) && !a.called().some((call) => call.startsWith('POST')), { screen, api: ofApi });
    if (what === 'nothing typed') {
      check('B3 the count on top and the focus on the first wrong field', (await a.alerts())[0] === 'Correct the 5 fields below. Nothing was stored' && (await a.run('document.activeElement.id')) === 'name', await a.alerts());
      await picture(a, 'signup-fields');
    }
  }
  // what the screen never sends, written down: an empty field is not the same to the API as a missing one
  for (const field of ['birthDate', 'cnhType']) {
    const answer = await api('POST', '', { ...DRIVER, [field]: '' });
    console.log(`     with "${field}": "" in the body the API answers ${answer.status} ${JSON.stringify(answer.body.errors ?? answer.body.detail)}`);
  }
  check('B3 nothing was stored by them', rows().length === 0, rows().length);

  console.log('\nB2. Sign-up with punctuation, then a PNG');
  await a.fill(DRIVER);
  await a.hold('/api/drivers');
  await a.press('Sign up');
  await until('the request held', async () => a.held);
  await a.shows('Signing you up');
  await picture(a, 'signup-loading');
  a.calls.length = 0;
  await a.release();
  await a.shows('You are registered');
  const [row] = rows();
  check('B2 201 and the photo screen', (await a.url()) === '/registration/photo' && a.called().includes('POST /api/drivers 201'), { url: await a.url(), calls: a.called() });
  check('B2 one row, with 14 and 11 digits', rows().length === 1 && row.CNPJ === '12345678000195' && row.CNHNumber === '12345678901', row);
  await picture(a, 'photo-form');
  const first = photo('cnh.png');
  await a.choose('Choose the photo', first);
  check('B2 name, size, "Send" and "Choose another", and nothing sent', (await a.text()).includes('cnh.png 1.2 MB PNG, BMP or JPEG, up to 5 MB Send Choose another') && a.sentPhotos === 0, await a.text());
  await picture(a, 'photo-chosen');
  await a.hold('/api/drivers/*/cnh-image');
  await a.press('Send');
  await until('the photo held', async () => a.held);
  await a.shows('Sending the photo');
  await picture(a, 'photo-loading');
  a.calls.length = 0;
  await a.release();
  await a.shows('Photo received');
  check('B2 "Photo received", and the person can rent', (await a.text()).includes('You can rent now. Choose a motorcycle See my registration'), await a.text());
  await picture(a, 'photo-done');

  console.log('\nB3. The sentences of "already registered", of the format and of the size');
  const again = await api('POST', '', onlyFilled(DRIVER));
  await a.press('My registration');
  await a.shows('Licence photo: received');
  check('B2 the registration shows what is stored (FT-037)', (await a.text()).includes('Name Driver One Company number (CNPJ) 12.345.678/0001-95 Birth date 15 May 1990 Licence number (CNH) 12345678901 Licence category A ✓ Licence photo: received Choose a motorcycle Send another photo'), await a.text());
  await picture(a, 'registration-view');
  await a.go('/registration/sign-up');
  await a.shows(ALREADY);
  check('B3 the sentence of "already registered" is the one of the API', again.status === 409 && again.body.detail === ALREADY && (await a.run('!document.querySelector("form")')), again);
  await picture(a, 'signup-already');
  const gif = photo('cnh.gif');
  const large = photo('large.png', MB5 + 1);
  const format = await upload(row.Id, gif);
  const size = await upload(row.Id, large);
  check('B3 format: the sentence of the screen is the one of the API', format.status === 400 && format.body.errors.file[0] === FORMAT, format);
  check('B3 size, one byte over: the sentence of the screen is the one of the API', size.status === 413 && size.body.detail === TOO_LARGE, size);
  const huge = await upload(row.Id, photo('huge.png', MB5 + 100_000));
  console.log(`     over the limit of the request the API answers ${huge.status} ${huge.body?.detail}`);

  console.log('\nB4. The blob');
  const blobs = await blobsOf(row.Id);
  const stored = async () => { const names = await blobsOf(row.Id); return { names, sha: names.length ? hash(await storage(names[0])) : null }; };
  check('B4 one blob, cnh/<driver id>/<name>.png, the name of the row, with the bytes that were sent',
    blobs.length === 1 && blobs[0].endsWith('.png') && rows()[0].CNHImageUrl === blobs[0] && hash(await storage(blobs[0])) === hash(first.bytes),
    { blobs, row: rows()[0].CNHImageUrl, stored: (await stored()).sha, sent: hash(first.bytes) });

  console.log('\nB5. "Send another photo", a JPEG, chosen twice');
  await a.press('My registration');
  await a.press('Send another photo');
  await a.shows('We have a photo. A new one takes its place');
  await picture(a, 'photo-replace');
  const jpeg = photo('other.jpg');
  await a.choose('Choose the photo', jpeg);
  await a.choose('Choose another', jpeg);
  check('B5 the file is shown after the second choice of the same one', (await a.run('document.querySelector(".file strong").textContent')) === 'other.jpg' && (await a.run('document.querySelector("input[type=file]").value')) === '', await a.text());
  await a.press('Send');
  await a.shows('Photo received');
  const afterJpeg = await stored();
  check('B5 one blob, the new one', afterJpeg.names.length === 1 && afterJpeg.names[0].endsWith('.jpg') && afterJpeg.sha === hash(jpeg.bytes), afterJpeg);

  console.log('\nB6. A GIF and a file over 5 MB');
  await a.press('My registration');
  await a.press('Send another photo');
  a.sentPhotos = 0;
  await a.choose('Choose the photo', gif);
  check('B6 cnh.gif: the sentence and "Choose another"', JSON.stringify(await a.alerts()) === JSON.stringify([FORMAT]) && (await a.text()).includes('Choose another'), await a.text());
  await picture(a, 'photo-format');
  await a.choose('Choose another', large);
  check('B6 one byte over 5 MB: the sentence', JSON.stringify(await a.alerts()) === JSON.stringify([TOO_LARGE]), await a.text());
  await picture(a, 'photo-too-large');
  await sleep(1000);
  check('B6 no request to cnh-image', a.sentPhotos === 0, a.sentPhotos);

  console.log('\nB7. A text named cnh.png');
  const text = photo('cnh.png', 2000, [...Buffer.from('this is a text, not a photo')]);
  await a.choose('Choose another', text);
  a.calls.length = 0;
  await a.press('Send');
  await until('the refusal', async () => (await a.alerts()).length && a.sentPhotos === 1);
  await until('the button', () => a.run('!document.querySelector(".message.busy")'));
  check('B7 the 400 of the API, and "Choose another"', JSON.stringify(await a.alerts()) === JSON.stringify([FORMAT]) && (await a.text()).includes('Choose another') && a.called().includes('POST /api/drivers/{id}/cnh-image 400'), { alerts: await a.alerts(), calls: a.called() });
  check('B7 the blob of before stays', JSON.stringify(await stored()) === JSON.stringify(afterJpeg), await stored());

  console.log('\nB8. Exactly 5 MB on a network slowed to take more than 30 seconds');
  const whole = photo('whole.png', MB5);
  await a.choose('Choose another', whole);
  await a.slow(130_000);
  const slowly = await a.sendAndFollow(120);
  await a.slow();
  check('B8 it takes more than 30 seconds, the part sent grows and it ends in "Photo received"', slowly.seconds > 30 && slowly.values.length > 5 && slowly.values.every((v, i) => !i || v > slowly.values[i - 1]) && (await a.text()).includes('Photo received'), { seconds: slowly.seconds, steps: slowly.values.length, from: slowly.values[0], to: slowly.values.at(-1), text: await a.text() });
  check('B8 one blob, the 5 MB', (await stored()).names.length === 1 && (await stored()).sha === hash(whole.bytes), await stored());

  console.log('\nB9. A token that has ended (20 seconds of life and the wait), then a photo close to 5 MB');
  await admin('', { method: 'PUT', body: JSON.stringify({ accessTokenLifespan: 20 }) });
  const b = await Tab.open(await browser.person());
  await b.signIn('driver');
  await b.press('My registration');
  const expected = ['GET /api/drivers/me 401', 'POST /protocol/openid-connect/token 200', 'GET /api/drivers/me 200', 'POST /api/drivers/{id}/cnh-image 200'];
  for (const [what, rate] of [['at full speed', -1], ['on a slowed network', 350_000]]) {
    const near = photo(`near-${rate === -1 ? 'fast' : 'slow'}.png`, MB5 - 1000);
    await b.press('My registration');
    await b.press('Send another photo');
    await b.choose('Choose the photo', near);
    await sleep(52_000);
    await b.slow(rate);
    b.calls.length = 0;
    const sending = await b.sendAndFollow(90);
    await b.slow();
    check(`B9 ${what}: the read 401, one renewal, the read 200, one cnh-image 200`, JSON.stringify(b.called()) === JSON.stringify(expected) && (rate === -1 || sending.seconds > 5), { calls: b.called(), seconds: sending.seconds });
    check(`B9 ${what}: one blob`, (await stored()).names.length === 1 && (await stored()).sha === hash(near.bytes), await stored());
  }
  await b.slow(350_000);
  await sleep(1000);
  const before = consoleErrors.length;
  const control = await b.run(`new Promise((done) => { const form = new FormData(); form.append('file', new Blob([new Uint8Array(${MB5 - 1000})]), 'cnh.png');
    const request = new XMLHttpRequest(); const from = Date.now(); request.open('POST', '${API[0]}/api/drivers/${row.Id}/cnh-image'); request.setRequestHeader('Authorization', 'Bearer not-valid');
    request.onloadend = () => done({ status: request.status, seconds: Math.round((Date.now() - from) / 1000) }); request.send(form); })`);
  await b.slow();
  await sleep(1000);
  // what the control itself left in the console is printed here and is not counted in B15
  const ofControl = consoleErrors.splice(before);
  console.log(`     control, in the console: ${JSON.stringify(ofControl)}`);
  console.log(`     control, a record: the same size sent with no valid token on the slowed network: ${control.status ? `the browser receives ${control.status}` : 'a broken connection (status 0)'}, after ${control.seconds} s`);
  await admin('', { method: 'PUT', body: JSON.stringify({ accessTokenLifespan: 300 }) });

  console.log('\nB12. The answers are cut after the API did the work');
  forget();
  const c = await Tab.open(await browser.person());
  await c.signIn('driver');
  await c.shows('Only A or AB can rent');
  await c.fill(DRIVER);
  await c.hold('/api/drivers', 'Response');
  await c.press('Sign up');
  const signedUp = await c.cut();
  await c.shows('No answer arrived');
  check('B12 UT-036 after the cut answer, the form as typed', signedUp === 201 && (await c.alerts())[0] === NO_ANSWER_SIGNUP && (await c.typed()).name === DRIVER.name, { signedUp, alerts: await c.alerts(), typed: await c.typed() });
  await picture(c, 'signup-no-answer');
  await c.run('document.querySelector("#name").value = ""');
  await c.press('Sign up');
  await until('the mistake of the name', () => c.run('Boolean(document.querySelector("#name-error"))'));
  const after = { alerts: await c.alerts(), fields: await c.fieldErrors(), link: await c.run('document.querySelector("[role=alert] a")?.getAttribute("href")'), nothingStored: (await c.text()).includes('Nothing was stored') };
  check('B12 UT-036 stays, with the link, when the next press finds a mistake: "Nothing was stored" is not said', JSON.stringify(after) === JSON.stringify({ alerts: [NO_ANSWER_SIGNUP], fields: { name: 'Name is required' }, link: '/registration', nothingStored: false }), after);
  await picture(c, 'signup-no-answer-mistake');
  await c.fill(DRIVER);
  await c.press('Sign up');
  await c.shows(ALREADY);
  check('B12 sent again, UT-035, and one row', rows().length === 1, rows().length);
  const second = rows()[0].Id;
  await c.press('Open my registration');
  await c.shows('Licence photo: not sent');
  await picture(c, 'registration-no-photo');
  await c.press('Send the photo');
  const cutPhoto = photo('cut.png');
  await c.choose('Choose the photo', cutPhoto);
  await c.hold('/api/drivers/*/cnh-image', 'Response');
  await c.press('Send');
  const received = await c.cut();
  await c.shows('No answer arrived');
  check('B12 UT-045 after the cut answer, with the file and "Send again"', received === 200 && JSON.stringify(await c.alerts()) === JSON.stringify([NO_ANSWER_PHOTO]) && (await c.text()).includes('cut.png 1.2 MB Send again'), { received, text: await c.text() });
  await picture(c, 'photo-error');
  await c.press('Send again');
  await c.shows('Photo received');
  check('B12 sent again, "Photo received", and one blob', (await blobsOf(second)).length === 1, await blobsOf(second));

  console.log('\nB13. Leave during the slow upload');
  await c.press('My registration');
  await c.press('Send another photo');
  const left = photo('left.png', MB5 - 1000);
  await c.choose('Choose the photo', left);
  await c.slow(200_000);
  await c.press('Send');
  await until('a part sent', async () => (await c.progress()) > 0);
  await c.press('My registration');
  await c.slow();
  await c.shows('Licence photo: received');
  await sleep(35_000);
  const kept = await blobsOf(second);
  const sha = hash(await storage(kept[0]));
  check('B13 My registration is not disturbed', (await c.url()) === '/registration' && (await c.alerts()).length === 0 && (await c.text()).includes('Licence photo: received'), await c.text());
  check('B13 the photo of before, or the new one, and never two', kept.length === 1 && [hash(cutPhoto.bytes), hash(left.bytes)].includes(sha), { photos: kept.length, is: sha === hash(cutPhoto.bytes) ? 'the one of before' : 'the new one' });

  console.log('\nB11. The storage stopped, then a photo');
  await c.press('Send another photo');
  const third = photo('third.png');
  await c.choose('Choose the photo', third);
  run('docker', ['stop', 'i28_storage']);
  c.calls.length = 0;
  await c.press('Send');
  await until('the answer', () => c.run('Boolean(document.querySelector("[role=alert]"))'), 60);
  check('B11 500 with its sentence, and the file stays with "Send again"', JSON.stringify(await c.alerts()) === JSON.stringify([FAILED]) && c.called().includes('POST /api/drivers/{id}/cnh-image 500') && (await c.text()).includes('third.png 1.2 MB Send again'), { text: await c.text(), calls: c.called() });
  await picture(c, 'photo-500');
  run('docker', ['start', 'i28_storage']);
  await until('the storage', async () => (await blobsOf(second)).length === 1, 60);
  await c.press('Send again');
  await c.shows('Photo received', 45);
  check('B11 started again, "Send again" works: one blob, the new one', (await blobsOf(second)).length === 1 && hash(await storage((await blobsOf(second))[0])) === hash(third.bytes), await blobsOf(second));

  console.log('\nB10. The database stopped, then the sign-up; and then a read');
  forget();
  const d = await Tab.open(await browser.person());
  await d.signIn('driver');
  await d.shows('Only A or AB can rent');
  await d.fill(DRIVER);
  run('docker', ['stop', 'i28_db']);
  d.calls.length = 0;
  await d.press('Sign up');
  await until('the answer', () => d.run('Boolean(document.querySelector("[role=alert]"))'), 45);
  check('B10 500 with its sentence, everything typed stays', JSON.stringify(await d.alerts()) === JSON.stringify([FAILED]) && d.called().includes('POST /api/drivers 500') && JSON.stringify(await d.typed()) === JSON.stringify(DRIVER) && !(await d.text()).includes('Nothing was stored'), { alerts: await d.alerts(), typed: await d.typed(), calls: d.called() });
  await picture(d, 'signup-error');
  await d.press('My registration');
  await d.shows('Try again', 45);
  check('UT-050 a read that fails: its sentence and "Try again"', (await d.text()).includes(`${FAILED} Try again`), await d.text());
  await picture(d, 'registration-error');
  run('docker', ['start', 'i28_db']);
  await until('the database and the API', async () => (await api('GET', '/me')).status === 404, 60);
  await d.press('Try again');
  await d.shows('You are not registered as a driver yet');
  await d.hold('/api/drivers/me');
  await d.press('Rent');
  await d.press('My registration');
  await until('the read held', async () => d.held);
  await d.shows('Loading your registration');
  await picture(d, 'registration-loading');
  await d.release();
  await d.press('Sign up');
  await d.fill(DRIVER);
  await d.press('Sign up');
  await d.shows('You are registered');
  check('B10 started again, sending works: one row', rows().length === 1, rows().length);

  console.log('\nB14. The whole path with the keyboard only, category B with an identifier nobody types');
  forget();
  const k = await Tab.open(await browser.person());
  const invisible = [];
  const key = async (name, code, extra = {}) => {
    for (const type of ['keyDown', 'keyUp']) await k.send('Input.dispatchKeyEvent', { type, key: name, code: name, windowsVirtualKeyCode: code, ...(type === 'keyDown' && extra) });
  };
  const digits = async (text) => { for (const digit of text) await k.send('Input.dispatchKeyEvent', { type: 'keyDown', key: digit, text: digit }).then(() => k.send('Input.dispatchKeyEvent', { type: 'keyUp', key: digit })); };
  const here = () => k.run('(() => { const el = document.activeElement; return { name: el.id || el.textContent.trim(), ring: getComputedStyle(el).outlineStyle !== "none" }; })()');
  async function tabTo(name) {
    for (let i = 0; i < 20; i += 1) {
      await k.key('Tab');
      const at = await here();
      if (at.name === name) { if (!at.ring) invisible.push(name); return; }
    }
    throw new Error(`Tab does not reach "${name}"`);
  }
  await k.go('/');
  await k.shows('Sign in to choose');
  await tabTo('Sign in');
  await k.key('Enter');
  await k.type('driver');
  await k.shows('Only A or AB can rent');
  await tabTo('name'); await k.send('Input.insertText', { text: DRIVER.name });
  await tabTo('cnpj'); await k.send('Input.insertText', { text: DRIVER.cnpj });
  await tabTo('birthDate');
  // the order of the parts of a date field follows the language of the browser
  const order = await k.run('new Intl.DateTimeFormat(navigator.language).formatToParts().map((p) => p.type).filter((t) => t !== "literal").join()');
  await digits(order.startsWith('month') ? '05151990' : '15051990');
  await tabTo('cnhNumber'); await k.send('Input.insertText', { text: DRIVER.cnhNumber });
  await tabTo('cnhType'); await key('b', 66, { text: 'b' });
  check('B14 the five fields are filled by the keyboard', JSON.stringify(await k.typed()) === JSON.stringify({ ...DRIVER, cnhType: 'B' }), await k.typed());
  await tabTo('Sign up');
  await k.key('Enter');
  await k.shows('You are registered');
  await tabTo('Choose the photo');
  await k.key('Enter');
  await k.give(photo('keys.png'));
  await k.shows('keys.png');
  check('B14 after the choice the focus is on "Send"', (await until('the focus', async () => (await here()).name === 'Send' && here())).ring, await here());
  await k.key('Enter');
  await k.shows('Photo received');
  check('B14 category B reads "Only A or AB can rent" and is offered no motorcycle (D271)', (await k.text()).includes('Photo received Only A or AB can rent See my registration'), await k.text());
  await picture(k, 'photo-done-category-b');
  await tabTo('See my registration');
  await k.key('Enter');
  await k.shows('Licence photo: received');
  check('B14 the path is completed, and the focus is visible at every stop', invisible.length === 0 && rows().length === 1 && rows()[0].CNHImageUrl !== null, { invisible, url: await k.url() });

  console.log('\nB15. The console of every tab, in every step');
  browser.checkConsole();
  const counted = {};
  for (const line of consoleErrors) {
    const text = line.replace(/kaspersky-labs\.com\/[^'" ]*/g, 'kaspersky-labs.com/<id>');
    counted[text] = (counted[text] ?? 0) + 1;
  }
  for (const [text, times] of Object.entries(counted)) console.log(`     ${times} x ${text.slice(0, 160)}`);
  const unexpected = Object.keys(counted).filter((text) => !/status of (400|401|404|409|500) |ERR_CONNECTION_RESET|kaspersky-labs\.com/.test(text));
  check('B15 no error in the console but the statuses caused on purpose', unexpected.length === 0, unexpected);

  console.log('\nB16. Pictures at 1100 and 390 pixels');
  const wide = layouts.filter(({ overflow }) => overflow > 0);
  const small = layouts.filter((at) => at.small.length);
  check(`B16 no horizontal scroll at 1100, 550, 390 or 320, in ${layouts.length / 4} states`, layouts.length > 0 && wide.length === 0, wide);
  check('B16 no button, link or field under 44 px', small.length === 0, small);

  if (ofPrototype) await prototype();
}

/** The same states of the prototype, without its bar and its notes, to be read beside the ones above. */
async function prototype() {
  const tab = await Tab.open(await browser.person());
  const page = pathToFileURL(resolve('docs/prototype/index.html')).href;
  mkdirSync(ofPrototype, { recursive: true });
  for (const state of ['signup-form-b', 'signup-loading', 'signup-fields', 'signup-already', 'signup-no-answer', 'photo-form', 'photo-replace', 'photo-chosen', 'photo-loading', 'photo-done', 'photo-format', 'photo-too-large', 'photo-error',
    'registration-loading', 'registration-view', 'registration-no-photo', 'registration-none', 'registration-error']) {
    await tab.go('about:blank'); await tab.go(`${page}#${state}`); await sleep(700);
    await tab.run('for (const id of ["bar", "notes"]) document.getElementById(id)?.remove()');
    for (const width of [1100, 390]) {
      await tab.send('Emulation.setDeviceMetricsOverride', { width, height: 600, deviceScaleFactor: 1, mobile: false });
      await tab.send('Emulation.setDeviceMetricsOverride', { width, height: await tab.run('Math.max(600, document.documentElement.scrollHeight)'), deviceScaleFactor: 1, mobile: false });
      await tab.savePicture(join(ofPrototype, `prototype-${state}-${width}.png`));
    }
  }
}

let stopped;
try { await checks(); } catch (error) { stopped = error; }
rmSync(photos, { recursive: true, force: true });
process.exit(await browser.close(stopped));
