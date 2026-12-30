// Opens every state of docs/prototype/ in a browser with no window and compares it with the README of the prototype,
// with docs/system-use-cases.md and with the code. No package: Node, its WebSocket and an installed Edge.
// node docs/milestone-2/087-screen-prototype/evidence/check-prototype.mjs [--dir <copy>] [--browser <path>] [--screenshots] [--only <part>[,<part>]]
// A part is one of PARTS; of two of them one screen or one use case can be asked: states:photo, walks:SUC-15.
// Exit 1 on a difference, or after 90 seconds. --only compares a part and says so: it is for deliberate-breaks.mjs.
import { spawn } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, extname, join, resolve } from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';
import { fileURLToPath, pathToFileURL } from 'node:url';

const started = Date.now();
const here = dirname(fileURLToPath(import.meta.url));
const root = resolve(here, '../../../..');
const option = (name) => { const at = process.argv.indexOf(name); return at < 0 ? null : process.argv[at + 1]; };
const folder = resolve(option('--dir') ?? join(root, 'docs/prototype'));
const EDGE = ['C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Microsoft/Edge/Application/msedge.exe', '/usr/bin/microsoft-edge'];
const browserPath = option('--browser') ?? EDGE.find(existsSync);
const TABS = 4;
/** `pages` needs no browser: the README against the use cases and the sentences of the code. */
const PARTS = ['pages', 'index', 'states', 'walks', 'waits', 'switches', 'keyboard', 'double-click'];
const only = process.argv.includes('--only') ? (option('--only') ?? '').split(',') : PARTS;
if (only.some((one) => !PARTS.includes(one.split(':')[0]))) { console.log(`--only takes ${PARTS.join(', ')}`); process.exit(1); }
const asked = (part, name) => only.some((one) => one === part || (one.startsWith(`${part}:`) && (!name || one === `${part}:${name}`)));
const read = (path) => readFileSync(path, 'utf8').replace(/\r/g, '');

const differences = new Set();
const differ = (text) => differences.add(text);
const compare = (what, a, b, inA, inB) => {
  if (!a.length || !b.length) differ(`${what}: nothing was read`);
  for (const one of a) if (!b.includes(one)) differ(`${what}: ${one} is in ${inA} and not in ${inB}`);
  for (const one of b) if (!a.includes(one)) differ(`${what}: ${one} is in ${inB} and not in ${inA}`);
};

// ---- What the pages and the code say ----

const readme = read(join(folder, 'README.md'));
const cellsOf = (line) => line.split(' | ').map((cell) => cell.replace(/^\| | \|$/g, '').trim());
const part = (from, to) => readme.split(from)[1]?.split(to)[0] ?? '';
const namesIn = (text) => [...text.matchAll(/`([a-z0-9-]+)`/g)].map((match) => match[1]);
const POINT = '#\\d+|PA-\\d+(?:, option [AB])?';
const pointsIn = (text) => [...text.matchAll(new RegExp(POINT, 'g'))].map((match) => match[0]);
/** What is said of a state, and in the same words of the title of its note. */
const MARKS = ['Not decided', 'Decided', 'Planned'];
const marksIn = (text) => Object.fromEntries(MARKS.map((mark) => [mark, pointsIn([...text.matchAll(new RegExp(`(?<![A-Za-z])${mark}: ([^.|]*)`, 'g'))].map((match) => match[1]).join(' '))]));
const quotes = (text) => [...text.matchAll(/"([^"]+)"( \((A|screen)\))?/g)].map(([, sentence, , mark]) => ({ sentence, mark }));

const rows = [];
const everyState = {}; // sentences and open points told once for all the states of a screen
for (const section of part('## Screens and states', '### Kinds a screen').split(/^### /m).slice(1)) {
  const screen = section.match(/^`([a-z]+)`/)?.[1];
  const prose = section.split('\n').filter((line) => !line.startsWith('|'));
  everyState[screen] = pointsIn(prose.find((line) => line.startsWith('Not decided on every state:')) ?? '');
  for (const line of section.split('\n').filter((one) => one.startsWith('| `'))) {
    const [name, kind, flow, shows] = cellsOf(line);
    rows.push({ name: name.replaceAll('`', ''), kind, flow, shows, screen, marks: { ...marksIn(shows), 'Not decided': [...everyState[screen], ...marksIn(shows)['Not decided']] } });
  }
}
const flowsIn = (text) => {
  let card = '';
  return text.split(/[,;]\s*/).flatMap((one) => {
    const [, suc, flow] = one.match(/^(SUC-\d+)? ?(main|[AE]\d+)$/) ?? [];
    card = suc ?? card;
    if (!flow && one !== 'section 3') differ(`flows: "${one}" was not understood`);
    return flow ? [`${card} ${flow}`] : [];
  });
};

const cards = read(join(root, 'docs/system-use-cases.md')).split(/^### (?=SUC-)/m).slice(1)
  .map((text) => ({ id: text.slice(0, 6), text: text.split(/^## /m)[0] }))
  .filter(({ text }) => /\*\*Screen:\*\* planned/.test(text));
const cardFlows = cards.flatMap(({ id, text }) => [`${id} main`, ...[...text.matchAll(/^ {2}- ([AE]\d+)\. /gm)].map((match) => `${id} ${match[1]}`)]);

/** The texts between double quotes of a C# file, with \0 in the place of each {value}. */
function literals(code) {
  const found = [];
  for (let i = 0; i < code.length; i += 1) {
    if (code.startsWith('//', i)) { i = code.indexOf('\n', i); if (i < 0) break; continue; }
    if (code[i] === "'") { i += code[i + 1] === '\\' ? 3 : 2; continue; }
    if (code[i] !== '"') continue;
    const interpolated = code[i - 1] === '$';
    let text = '';
    for (i += 1; i < code.length && code[i] !== '"' && code[i] !== '\n'; i += 1) {
      if (code[i] === '\\') { i += 1; text += code[i]; } else if (interpolated && code[i] === '{' && code[i + 1] !== '{') {
        for (let depth = 1; depth && i < code.length;) { i += 1; if (code[i] === '{') depth += 1; if (code[i] === '}') depth -= 1; }
        text += '\0';
      } else text += code[i];
    }
    found.push(text);
  }
  return found;
}
const source = join(root, 'MotorcycleRental/src');
const sentences = readdirSync(source, { recursive: true }).filter((file) => file.endsWith('.cs') && !/[\\/](bin|obj)[\\/]/.test(file))
  .flatMap((file) => literals(read(join(source, file)))).filter((text) => text.replaceAll('\0', '').length >= 10);
const fromApi = sentences.map((text) => new RegExp(`^${text.split('\0').map(RegExp.escape ?? ((one) => one.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'))).join('.+')}$`));

const catalog = read(join(source, 'MotorcycleRental.Domain/Pricing/RentalPlanCatalog.cs'));
const extraDay = Number(catalog.match(/ExtraDayCharge = (\d+)m/)?.[1]);
const plans = [...catalog.matchAll(/RentalPlan\.Days(\d+), DailyRate: ([\d.]+)m, EarlyReturnPenaltyRate: ([\d.]+)m/g)].map(([, days, day, rate]) => ({ days: +days, day: +day, rate: +rate }));
const reais = (amount) => `R$ ${amount.toFixed(2)}`;
/** The rule of BR-19 to BR-21 written again, so that the prototype is compared with something that is not itself. */
function returned(days, date) {
  const plan = plans.find((one) => one.days === days);
  const used = Math.max(1, Math.round((Date.parse(`${date} UTC`) - Date.parse('11 June 2030 UTC')) / 86400000));
  const base = Math.min(used, days) * plan.day;
  const penalty = Math.max(0, days - used) * plan.day * plan.rate;
  const extra = Math.max(0, used - days) * extraDay;
  const sentence = used < days ? (penalty ? `Early return detected. A penalty of ${reais(penalty)} will be applied.` : 'Early return detected. No penalty will be applied; the days used are charged.')
    : extra ? `Late return detected. An additional fee of ${reais(extra)} will be applied.` : 'Return on expected date. No additional charges.';
  return { used, base, penalty, extra, final: base + penalty + extra, sentence };
}

// ---- The browser ----

// The pages are handed to the browser by the protocol and not by a port: an antivirus that writes its own script in
// every page that comes by HTTP would be taken for a request of the prototype.
const BASE = 'https://prototype.test/index.html';
function answer(url) {
  const path = new URL(url).pathname.slice(1);
  const type = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css' }[extname(path)];
  if (!type || !existsSync(join(folder, path))) return { responseCode: 404 };
  return { responseCode: 200, responseHeaders: [{ name: 'content-type', value: `${type}; charset=utf-8` }], body: readFileSync(join(folder, path)).toString('base64') };
}
const FILE = pathToFileURL(join(folder, 'index.html')).href;

let browser;
let profile;
let socket;
async function close() {
  if (!browser) return;
  if (socket?.readyState === 1) socket.send(JSON.stringify({ id: 0, method: 'Browser.close' }));
  for (let i = 0; i < 40 && browser.exitCode === null; i += 1) await sleep(50);
  if (browser.exitCode === null) browser.kill();
  for (let i = 0; i < 20; i += 1) { try { rmSync(profile, { recursive: true, force: true }); return; } catch { await sleep(150); } }
  console.log('the temporary profile could not be erased');
}
setTimeout(async () => { console.log('DIFFERENCE it did not end in 90 seconds'); await close(); process.exit(1); }, 90000).unref();

const waiting = new Map();
let lastId = 0;
const send = (method, params = {}, sessionId = undefined) => new Promise((done, fail) => {
  lastId += 1;
  waiting.set(lastId, { done, fail, method });
  socket.send(JSON.stringify({ id: lastId, method, params, sessionId }));
});

/** Code given to the page: what was drawn, and the look. */
const DRAWN = `(() => {
  const main = document.querySelector('main');
  const flat = (text) => text.replace(/\\s+/g, ' ').trim();
  const rgba = (text) => { const [r, g, b, a = 1] = text.match(/[\\d.]+/g).map(Number); return [r, g, b, a]; };
  const over = (top, below) => [0, 1, 2].map((i) => top[i] * top[3] + below[i] * (1 - top[3]));
  const light = (color) => { const [r, g, b] = color.map((v) => v / 255).map((v) => v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4); return 0.2126 * r + 0.7152 * g + 0.0722 * b; };
  const chain = (el) => { const all = []; for (; el; el = el.parentElement) all.unshift(getComputedStyle(el)); return all; };
  const problems = [];
  const contrast = (el, text, pseudo) => {
    const styles = chain(el);
    let below = [255, 255, 255];
    let opacity = 1;
    for (const style of styles) { below = over(rgba(style.backgroundColor), below); opacity *= Number(style.opacity); }
    const color = rgba(getComputedStyle(el, pseudo).color);
    color[3] *= opacity;
    const [a, b] = [light(over(color, below)), light(below)].sort((x, y) => y - x);
    const ratio = (a + 0.05) / (b + 0.05);
    if (ratio < 4.5) problems.push('contrast ' + ratio.toFixed(2) + ' in "' + flat(text).slice(0, 40) + '"');
  };
  let texts = 0;
  for (const el of document.body.querySelectorAll('*')) {
    if (['SCRIPT', 'OPTION'].includes(el.tagName) || !el.checkVisibility()) continue;
    const own = [...el.childNodes].filter((node) => node.nodeType === 3 && node.data.trim()).map((node) => node.data).join(' ') || (el.matches('input, select') && el.value);
    if (own) { texts += 1; contrast(el, own); }
    for (const pseudo of ['::before', '::after']) { const { content } = getComputedStyle(el, pseudo); if (!['none', 'normal', '""'].includes(content)) contrast(el, content, pseudo); }
    if (el.getBoundingClientRect().right > innerWidth + 1) problems.push('wider than the window: ' + el.tagName.toLowerCase() + ' ' + flat(el.textContent).slice(0, 30));
    if (el.matches('input, select, textarea') && ![...el.labels].some((label) => flat(label.textContent))) problems.push('a field with no label: ' + (el.id || el.name || el.type));
    for (const id of (el.getAttribute('aria-describedby') ?? '').split(' ').filter(Boolean)) if (!document.getElementById(id)) problems.push('aria-describedby points to nothing: ' + id);
    if (el.matches('.driver button, .driver #menu a, .driver .field input, .driver .field select') && el.getBoundingClientRect().height < 43.5) problems.push('lower than 44 px: ' + flat(el.textContent || el.id));
  }
  if (document.documentElement.scrollWidth > innerWidth) problems.push('scrolls sideways');
  if (!main.querySelector('h1')) problems.push('no h1');
  const fields = (el) => Object.fromEntries([...el.querySelectorAll('[data-field]')].map((one) => [one.dataset.field, flat(one.textContent)]));
  return {
    state: main.dataset.state, kind: main.dataset.kind, title: document.title, text: flat(main.innerText), html: main.innerHTML, texts, problems: [...new Set(problems)],
    marks: [...document.querySelectorAll('#notes li strong, #notes .switch h2')].flatMap((el) => (el.textContent.match(/${POINT.replaceAll('\\', '\\')}/g) ?? ['nothing']).map((point) => [(el.closest('ul')?.previousElementSibling ?? el).textContent.split(':')[0], point])),
    fields: fields(main), plans: [...main.querySelectorAll('[data-plan]')].map((el) => ({ days: el.dataset.plan, ...fields(el) })),
  };
})()`;
/** Keeps, in order, each state that was drawn since the page was opened. */
const WATCH = `window.__seen = []; new MutationObserver((all) => { for (const { target } of all) if (target.dataset.state) __seen.push(target.dataset.state); }).observe(document, { subtree: true, attributes: true, attributeFilter: ['data-state'] });`;

class Tab {
  static async open() {
    const tab = new Tab();
    const { targetId } = await send('Target.createTarget', { url: 'about:blank' });
    ({ sessionId: tab.session } = await send('Target.attachToTarget', { targetId, flatten: true }));
    for (const domain of ['Page', 'Runtime', 'Network', 'Log']) await tab.send(`${domain}.enable`);
    await tab.send('Fetch.enable', { patterns: [{ urlPattern: 'https://prototype.test/*' }] });
    await tab.send('Emulation.setFocusEmulationEnabled', { enabled: true });
    await tab.send('Page.addScriptToEvaluateOnNewDocument', { source: WATCH });
    return tab;
  }
  send(method, params) { return send(method, params, this.session); }
  async run(expression) {
    const { result, exceptionDetails } = await this.send('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
    if (exceptionDetails) throw new Error(exceptionDetails.exception?.description ?? exceptionDetails.text);
    return result.value;
  }
  async until(expression, limit = 5000) {
    for (const end = Date.now() + limit; Date.now() < end; await sleep(25)) { try { if (await this.run(expression)) return true; } catch { /* the page is being changed */ } }
    return false;
  }
  size(width, height = 800, deviceScaleFactor = 1) { return this.send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor, mobile: false }); }
  /** A fresh page at the address, and not only another state of the page that was open. */
  async fresh(address) {
    await this.send('Page.navigate', { url: 'about:blank' });
    await this.until(`location.href === 'about:blank'`);
    await this.send('Page.navigate', { url: address });
    return this.until(`document.readyState === 'complete' && location.href === ${JSON.stringify(address)} && document.querySelector('h1')`);
  }
  at(name, limit) { return this.until(`document.querySelector('main')?.dataset.state === '${name}'`, limit); }
  async key(key, code, text) {
    await this.send('Input.dispatchKeyEvent', { type: text ? 'keyDown' : 'rawKeyDown', key, code: key === ' ' ? 'Space' : key, windowsVirtualKeyCode: code, text });
    await this.send('Input.dispatchKeyEvent', { type: 'keyUp', key, code: key === ' ' ? 'Space' : key, windowsVirtualKeyCode: code });
  }
}

/** What the screen has that leads to `next`; of several, the one that goes on to `after`. Never the bar or the notes. */
const leads = (next, after) => `(() => { const all = [...document.querySelectorAll('#frame [data-go="${next}"]')].filter((el) => !el.disabled && el.checkVisibility());
  return all.find((el) => el.dataset.then?.split(' ')[0] === '${after}') ?? all[0]; })()`;

/** Follows the states by pressing what is on the screen; what comes by itself is waited for. */
async function walk(tab, address, states, what, press) {
  if (!await tab.fresh(`${address}#${states[0]}`)) return differ(`${what}: the page was not drawn`);
  if (!await tab.at(states[0])) return differ(`${what}: ${states[0]} was not drawn`);
  for (let i = 1; i < states.length; i += 1) {
    const element = leads(states[i], states[i + 1]);
    const pressed = await tab.run(`Boolean(${element})`) && await press(tab, element);
    if (!await tab.until(`__seen[${i}]`) || await tab.run(`__seen[${i}]`) !== states[i]) return differ(`${what}: ${pressed ? 'the button' : 'nothing'} leads from ${states[i - 1]} to ${states[i]}`);
  }
  return null;
}
const click = async (tab, element) => { await tab.run(`${element}.click()`); return true; };
let stops = 0;
async function byKeyboard(tab, element) {
  if (await tab.run(`Boolean(document.querySelector('[name=plan]'))`)) await plansByArrow(tab);
  for (let i = 0; i < 60; i += 1) {
    await tab.key('Tab', 9);
    const { here: arrived, seen, name, button } = await tab.run(`(() => { const el = document.activeElement; const { outlineStyle, outlineWidth } = getComputedStyle(el);
      return { here: el === ${element}, button: el.tagName === 'BUTTON', name: el.tagName + ' ' + (el.id || el.textContent).trim().slice(0, 30), seen: el !== document.body && outlineStyle === 'solid' && parseFloat(outlineWidth) >= 3 }; })()`);
    stops += 1;
    if (!seen && !name.startsWith('BODY')) differ(`keyboard: the focus is not seen in ${name}`);
    if (arrived) { if (button && stops % 2) await tab.key(' ', 32, ' '); else await tab.key('Enter', 13, '\r'); return true; }
  }
  return false;
}
async function plansByArrow(tab) {
  for (let i = 0; i < 20 && !await tab.run(`document.activeElement.name === 'plan'`); i += 1) await tab.key('Tab', 9);
  await tab.key('ArrowDown', 40);
  if (!await tab.run(`document.querySelectorAll('[name=plan]')[1].checked`)) differ('keyboard: the arrow does not change the plan');
}

// ---- The comparisons ----

const drawn = new Map();
const counts = { texts: 0, walks: 0 };
const SCREENSHOTS = { admin: ['fleet-list', 'new-form', 'notifications-new'], driver: ['signin-start', 'signup-form', 'signup-form-b', 'photo-form', 'registration-view', 'available-list', 'confirm-form', 'rentals-list', 'rental-active', 'return-early', 'return-done', 'return-done-b', 'payment-waiting'] };

const chains = part('## Walks', '## Screens').split('\n').filter((line) => line.startsWith('| SUC-')).flatMap((line) => {
  const [card, states] = cellsOf(line);
  return states.split(';').map((one) => ({ card, states: namesIn(one) }));
});
/** The driver from the sign-in to the payment: the walks of the README, each from where the one before ended. */
const wholeDriver = ['signin-start'];
for (let next; (next = chains.find(({ states }) => states[0] === wholeDriver.at(-1) && !wholeDriver.includes(states[1]) && !states.includes('fleet-list'))); wholeDriver.push(...next.states.slice(1)));

async function prepare() {
  profile = mkdtempSync(join(tmpdir(), 'prototype-check-'));
  browser = spawn(browserPath, ['--headless=new', '--remote-debugging-port=0', `--user-data-dir=${profile}`, '--no-first-run', '--no-default-browser-check',
    '--host-resolver-rules=MAP * ~NOTFOUND', // no name is looked up: nothing leaves the machine, and a page opens in 0.1 s and not in 2
    '--disable-extensions', '--disable-background-networking', '--disable-background-timer-throttling', '--disable-renderer-backgrounding', '--disable-backgrounding-occluded-windows', 'about:blank'], { stdio: 'ignore' });
  let port;
  for (let i = 0; i < 400 && !port; i += 1) { await sleep(25); try { port = read(join(profile, 'DevToolsActivePort')).split('\n'); if (!port[1]) port = null; } catch { /* not yet */ } }
  if (!port) { console.log('DIFFERENCE the browser did not start'); await close(); process.exit(1); }
  socket = new WebSocket(`ws://127.0.0.1:${port[0]}${port[1]}`);
  await new Promise((done, fail) => { socket.onopen = done; socket.onerror = fail; });
  socket.onmessage = ({ data }) => {
    const { id, result, error, method, params, sessionId } = JSON.parse(data);
    if (!id) { listen(method, params, sessionId); return; }
    const { done, fail, method: asked } = waiting.get(id) ?? {};
    waiting.delete(id);
    if (error) fail?.(new Error(`${asked}: ${error.message}`)); else done?.(result);
  };
  let requests = 0;
  const allowed = [BASE, FILE].flatMap((address) => ['index.html', 'style.css', 'states.js', 'app.js'].map((file) => new URL(file, address).href));
  function listen(method, params, sessionId) {
    if (method === 'Fetch.requestPaused') send('Fetch.fulfillRequest', { requestId: params.requestId, ...answer(params.request.url) }, sessionId).catch(() => {});
    if (method === 'Network.requestWillBeSent') {
      requests += 1;
      const url = params.request.url.split('#')[0];
      if (!allowed.includes(url) && !/^(data:|about:)/.test(url)) differ(`quiet: a request to ${url}`);
    }
    if (method === 'Runtime.exceptionThrown') differ(`quiet: an error in the page: ${params.exceptionDetails.exception?.description?.split('\n')[0] ?? params.exceptionDetails.text}`);
    if (method === 'Runtime.consoleAPICalled' && params.type === 'error') differ(`quiet: an error in the console: ${params.args[0]?.value}`);
    if (method === 'Log.entryAdded' && params.entry.level === 'error') differ(`quiet: an error in the console: ${params.entry.text}`);
  }
  const tabs = await Promise.all(Array.from({ length: Math.min(TABS, tasks.length) }, () => Tab.open()));
  return { tabs, requests: () => requests };
}

async function lists(tab) {
  if (!await tab.fresh(BASE)) return differ('index: the page was not drawn');
  const inCode = await tab.run(`Object.entries(STATES).map(([name, { screen, kind }]) => name + ' ' + screen + ' ' + kind)`);
  const inIndex = await tab.run(`[...document.querySelectorAll('.index a')].map((el) => el.getAttribute('href').slice(1))`);
  compare('states', rows.map(({ name, screen, kind }) => `${name} ${screen} ${kind}`), inCode, 'the README', 'states.js');
  compare('index', rows.map(({ name }) => name), inIndex, 'the README', 'the index');
  counts.code = inCode.length;
  const problems = [];
  for (const width of [360, 1280]) { await tab.size(width); problems.push(...(await tab.run(DRAWN)).problems); }
  for (const problem of problems) differ(`look: the index: ${problem}`);
  // An unknown address, and one that every object of the language answers to
  for (const name of ['nope-nope', 'constructor']) {
    await tab.fresh(`${BASE}#${name}`);
    const { text, state } = await tab.run(DRAWN);
    if (state || !text.includes('This state does not exist') || await tab.run(`document.documentElement.outerHTML.includes('${name}')`)) differ(`unknown address: #${name} draws "${text.slice(0, 60)}"`);
  }
  return null;
}

async function check(tab, row) {
  const { name, kind, shows, screen } = row;
  if (!await tab.run(`Boolean(typeof STATES === 'object')`).catch(() => false)) await tab.fresh(BASE);
  await tab.size(360);
  await tab.run(`location.hash = '${name}'`);
  if (!await tab.at(name, 2000)) return differ(`states: ${name} was not drawn at its address`);
  const page = await tab.run(DRAWN);
  await tab.size(1280);
  const wide = await tab.run(DRAWN);
  drawn.set(name, page);
  counts.texts += page.texts + wide.texts;
  if (page.kind !== kind) differ(`states: ${name} is ${page.kind} when drawn and ${kind} in the README`);
  if (!page.title.startsWith(name)) differ(`states: the title of ${name} is "${page.title}"`);
  for (const [width, { problems }] of [[360, page], [1280, wide]]) for (const problem of problems) differ(`look: ${name} at ${width} px: ${problem}`);
  if (!page.texts) differ(`look: ${name} has no text`);
  for (const { sentence } of quotes(shows)) if (!page.text.includes(sentence)) differ(`text: ${name} does not show "${sentence}"`);
  if (screen === 'payment' && !page.text.includes('Simulated payment: no real money moves')) differ(`text: ${name} does not say that the payment is simulated`);
  for (const mark of MARKS) {
    const noted = page.marks.filter(([title]) => title === mark).map(([, point]) => point);
    if (row.marks[mark].length || noted.length) compare(`${mark.toLowerCase()} in ${name}`, [...new Set(row.marks[mark]), 'read'], [...new Set(noted), 'read'], 'the README', 'the note');
  }
  for (const [title, point] of page.marks) if (!MARKS.includes(title)) differ(`notes: ${point} of ${name} is under "${title}"`);
  return null;
}

async function leaving(tab) {
  await tab.fresh(`${BASE}#new-form`);
  await click(tab, leads('new-loading'));
  await tab.at('new-loading');
  await tab.run(`(() => { const list = document.querySelector('#pick-state'); list.value = 'new-fields'; list.dispatchEvent(new Event('change', { bubbles: true })); })()`);
  await tab.at('new-fields');
  await sleep(2000);
  const now = await tab.run(`document.querySelector('main').dataset.state`);
  if (now !== 'new-fields') differ(`wait: who left the loading for new-fields was taken to ${now}`);
}
async function twice(tab) {
  await tab.fresh(`${BASE}#new-form`);
  await tab.run(`(() => { const button = ${leads('new-loading')}; button.click(); button.click(); })()`);
  await tab.at('fleet-registered');
  await sleep(1200);
  const seen = (await tab.run('__seen')).join(' > ');
  if (seen !== 'new-form > new-loading > fleet-registered') differ(`wait: two clicks drew ${seen}`);
  await tab.run('history.back()');
  await sleep(1200);
  const now = await tab.run(`document.querySelector('main').dataset.state`);
  if (now !== 'new-form') differ(`wait: Back from the result leads to ${now} and not to the form`);
}
async function staying(tab) {
  await tab.fresh(`${BASE}#new-loading`);
  await sleep(2000);
  const now = await tab.run(`document.querySelector('main').dataset.state`);
  if (now !== 'new-loading') differ(`wait: a loading opened by its address went to ${now}`);
}
async function switches(tab) {
  for (const [a, b] of [['signup-form', 'signup-form-b'], ['return-done', 'return-done-b']]) {
    await tab.fresh(`${BASE}#${a}`);
    for (const to of [b, a]) {
      await tab.run(`document.querySelector('.switch [data-go="${to}"]')?.click()`);
      if (!await tab.at(to, 2000) || await tab.run(`document.querySelector('.switch [aria-pressed="true"]')?.dataset.go`) !== to) differ(`switch: it does not lead to ${to}, marked as chosen`);
    }
  }
}
async function photograph(tab, name, width) {
  await tab.fresh(`${BASE}#${name}`);
  await tab.size(width, 800, 2);
  const height = await tab.run('document.documentElement.scrollHeight');
  const { data } = await tab.send('Page.captureScreenshot', { format: 'png', captureBeyondViewport: true, clip: { x: 0, y: 0, width, height, scale: 1 } });
  mkdirSync(join(here, 'screens'), { recursive: true });
  writeFileSync(join(here, 'screens', `${name}.png`), Buffer.from(data, 'base64'));
}

// Everything that needs the browser, the slow ones first: each tab takes the next one
const inPart = (part, ...list) => (asked(part) ? list : []);
const tasks = [
  ...inPart('keyboard', (tab) => walk(tab, BASE, wholeDriver, 'keyboard', byKeyboard)),
  ...inPart('double-click', (tab) => walk(tab, FILE, wholeDriver, 'double click', click)),
  ...inPart('waits', leaving, twice, staying),
  ...inPart('switches', switches),
  ...inPart('index', lists),
  ...inPart('walks', ...chains.filter(({ card }) => asked('walks', card)).map(({ card, states }) => async (tab) => { if (await walk(tab, BASE, states, `walk ${card}`, click) === null) counts.walks += 1; })),
  ...inPart('states', ...rows.filter(({ screen }) => asked('states', screen)).map((row) => (tab) => check(tab, row))),
  ...(process.argv.includes('--screenshots') ? Object.entries(SCREENSHOTS).flatMap(([role, names]) => names.map((name) => (tab) => photograph(tab, name, role === 'admin' ? 1280 : 390))) : []),
];
const known = [...PARTS, ...rows.map(({ screen }) => `states:${screen}`), ...chains.map(({ card }) => `walks:${card}`)];
for (const one of only) if (!known.includes(one)) differ(`--only ${one}: there is no such screen or use case`);
let opened;
try {
  if (tasks.length) opened = await prepare();
  await Promise.all((opened?.tabs ?? []).map(async (tab) => {
    for (let task; (task = tasks.shift());) await task(tab).catch((error) => differ(`the check stopped: ${error.message.split('\n')[0]}`));
  }));
} finally {
  await close();
}

const flows = rows.flatMap(({ flow }) => flowsIn(flow));
const withNone = part('## Flows with no state', '## ').split('\n').filter((line) => line.startsWith('| SUC-')).flatMap((line) => flowsIn(cellsOf(line)[0]));
const marked = quotes(part('## Screens and states', '## Flows with no state'));
const returns = rows.filter(({ shows }) => shows.includes('used, base'));

// What the pages say, compared with no browser
if (asked('pages')) {
  compare('flows', cardFlows, [...new Set([...flows, ...withNone])], 'the system use cases', 'the README');
  for (const flow of withNone) if (flows.includes(flow)) differ(`flows: ${flow} is in a state and in the list of the ones with none`);
  compare('walks', cards.map(({ id }) => id), [...new Set(chains.map(({ card }) => card))], 'the system use cases', 'the walks');

  for (const { sentence, mark } of marked) {
    if (!mark) differ(`sentence: "${sentence}" has no mark`);
    if (mark === 'A' && !fromApi.some((one) => one.test(sentence))) differ(`sentence: the API does not say "${sentence}"`);
  }
  const stated = part('### Kinds a screen', '## ').split('\n').filter((line) => line.startsWith('- No ')).flatMap((line) => { const [kind, ...screens] = namesIn(line.split(':')[0]); return screens.map((screen) => `${screen} ${kind}`); });
  const missing = Object.keys(everyState).flatMap((screen) => ['empty', 'loading', 'error', 'success'].filter((kind) => !rows.some((row) => row.screen === screen && row.kind === kind)).map((kind) => `${screen} ${kind}`));
  compare('kinds a screen does not have', missing, stated, 'the tables', 'the list');
}

// What was drawn, compared with the prices and with itself
if (asked('states')) {
  const same = Map.groupBy([...drawn], ([, { html }]) => html);
  for (const group of same.values()) if (group.length > 1) differ(`text: the same is drawn in ${group.map(([name]) => name).sort().join(', ')}`);
  const expect = (where, field, shown, right) => { if (shown !== right) differ(`amounts: ${where}: ${field} is ${shown} and should be ${right}`); };
  if (asked('states', 'available')) {
    const shownPlans = drawn.get('available-list')?.plans ?? [];
    compare('plans', plans.map(({ days }) => String(days)), shownPlans.map(({ days }) => days), 'the catalog', 'available-list');
    for (const { days, day, rate } of plans) {
      const shown = shownPlans.find((one) => one.days === String(days)) ?? {};
      for (const [field, right] of Object.entries({ day: reais(day), total: reais(day * days), early: rate ? `${rate * 100}% of the unused days` : 'no penalty', extra: reais(extraDay) })) expect(`the plan of ${days} days`, field, shown[field], right);
    }
  }
  if (asked('states', 'return')) {
    if (returns.length !== 5) differ(`amounts: ${returns.length} returns in the README and not 5`);
    for (const { name, shows } of returns) {
      const { fields = {}, text = '' } = drawn.get(name) ?? {};
      const right = returned(name === 'return-no-penalty' ? 30 : 7, fields.date);
      for (const [field, value] of Object.entries({ days: String(right.used), base: reais(right.base), penalty: reais(right.penalty), extra: reais(right.extra), final: reais(right.final) })) expect(name, field, fields[field], value);
      if (!text.includes(right.sentence)) differ(`amounts: ${name} does not say "${right.sentence}"`);
      const told = `${fields.date?.replace(' 2030', '')}: ${right.used} day${right.used > 1 ? 's' : ''} used, base ${right.base.toFixed(2)}, penalty ${right.penalty.toFixed(2)}, extra ${right.extra.toFixed(2)}, final ${right.final.toFixed(2)}`;
      if (!shows.includes(told)) differ(`amounts: the README does not say of ${name} "${told}"`);
    }
  }
  if (asked('states', 'confirm')) expect('confirm-form', 'the total', drawn.get('confirm-form')?.fields.final, reais(7 * plans[0].day));
  const charged = reais(returned(7, '14 June 2030').final);
  for (const { name, screen } of rows) if (asked('states', screen) && (screen === 'payment' || /^(rental-completed|return-(confirm|loading|done|done-b|no-answer|still-running))$/.test(name)) && !drawn.get(name)?.text.includes(charged)) differ(`amounts: ${name} does not show ${charged}`);
}

for (const difference of [...differences].sort()) console.log(`DIFFERENCE ${difference}`);
if (only.length < PARTS.length) console.log(`PARTIAL: only ${only.join(', ')} compared; the numbers below are not of the whole check`);
console.log(`screens ${Object.keys(everyState).length}, states ${rows.length} in the README, ${counts.code ?? 0} in the prototype, ${drawn.size} drawn`);
console.log(`walks: ${new Set(chains.map(({ card }) => card)).size} use cases of ${cards.length}, ${counts.walks} of ${chains.length} walks end; SUC-19 is left out (D201)`);
console.log(`flows: ${cardFlows.length} in the ${cards.length} use cases, ${new Set(flows).size} in a state, ${withNone.length} in the list of the ones with none`);
console.log(`sentences: ${marked.filter(({ mark }) => mark === 'A').length} of the API, ${marked.filter(({ mark }) => mark === 'screen').length} of the screen; amounts: ${plans.length} plans, ${returns.length} returns`);
console.log(`look: ${counts.texts} texts measured at 360 and 1280 px; keyboard: ${wholeDriver.length} states, ${stops} stops of the focus; double click: ${wholeDriver.length} states; requests: ${opened?.requests() ?? 0}, all to be of the folder`);
console.log(`${((Date.now() - started) / 1000).toFixed(0)} seconds, ${differences.size} differences`);
process.exit(differences.size ? 1 : 0);
