// A real browser against the disposable copy of the local stack, for the checks that are run by hand (#32, #33 and the
// screens after them). No package: Node, its WebSocket and an installed Edge (or the program of BROWSER).
//   folder=$(bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh make)
// It writes the ".env" of the copy, with passwords made here at random; it reads none and prints none.
import { execFileSync, spawn } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';

export const PAGE = 'http://localhost:4200';
export const API = ['http://localhost:8080', 'http://localhost:5067']; // of the copy, and of the SDK
export const PROVIDER = 'http://localhost:8180';
export const REALM = `${PROVIDER}/realms/moto-rental`;
export const bash = process.platform === 'win32' ? 'C:/Program Files/Git/bin/bash.exe' : 'bash';

let failures = 0;
export const check = (what, passed, seen) => {
  if (!passed) failures += 1;
  console.log(`${passed ? 'ok  ' : 'FAIL'} ${what}${passed && seen === undefined ? '' : `: ${typeof seen === 'string' ? seen : JSON.stringify(seen)}`}`);
};
export const until = async (what, ask, seconds = 20) => {
  for (const end = Date.now() + seconds * 1000; Date.now() < end; await sleep(100)) {
    const answer = await ask().catch(() => false);
    if (answer) return answer;
  }
  throw new Error(`waited ${seconds} s for: ${what}`);
};

/** The copy of the stack in this folder, with passwords of this run. */
export function localCopy(copy) {
  const stack = join(copy, 'MotorcycleRental');
  const secret = { admin: randomBytes(24).toString('hex'), driver: randomBytes(24).toString('hex'), console: randomBytes(24).toString('hex'), database: randomBytes(24).toString('hex') };
  const run = (program, args) => execFileSync(program, args, { cwd: stack, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'] });
  const form = (fields) => ({ method: 'POST', body: new URLSearchParams(fields) });
  const tokenOf = async (realm, fields) => (await (await fetch(`${PROVIDER}/realms/${realm}/protocol/openid-connect/token`, form({ grant_type: 'password', ...fields }))).json()).access_token;

  /** The administration of the provider. */
  async function admin(path, options = {}) {
    const token = await tokenOf('master', { client_id: 'admin-cli', username: 'admin', password: secret.console });
    const answer = await fetch(`${PROVIDER}/admin/realms/moto-rental${path}`, { ...options, headers: { authorization: `Bearer ${token}`, 'content-type': 'application/json' } });
    if (!answer.ok) throw new Error(`the administration of the provider answered ${answer.status} to ${path}`);
    return answer.status === 200 ? answer.json() : null;
  }

  /** The identity provider of the copy, stopped and started again. */
  const provider = {
    stop: () => run('docker', ['stop', 'i28_keycloak']),
    async start() {
      run('docker', ['start', 'i28_keycloak']);
      await until('the provider', async () => (await fetch(`${REALM}/.well-known/openid-configuration`)).ok, 180);
    },
  };

  return {
    stack, secret, run, admin, provider,
    /** A token of a test person, for a request with no browser. */
    token: (person) => tokenOf('moto-rental', { client_id: 'moto-rental-cli', username: `${person}@example.test`, password: secret[person] }),
    /** What the copy had is erased: a password of before would stay in its database. */
    start(...services) {
      writeFileSync(join(stack, '.env'), `TEST_ADMIN_PASSWORD=${secret.admin}\nTEST_DRIVER_PASSWORD=${secret.driver}\nKEYCLOAK_ADMIN_PASSWORD=${secret.console}\nPOSTGRES_PASSWORD=${secret.database}\n`);
      run(bash, ['init-env.sh']);
      run('docker', ['compose', 'down', '--volumes']);
      run('docker', ['compose', 'up', '--detach', '--build', '--wait', ...services]);
    },
  };
}

/**
 * Starts the browser. "Tab" is a page of it, and may be extended; "person()" is a set of cookies of its own, as another
 * computer; "said" is what the console of every tab said; "close()" ends the browser and gives the exit code of the run.
 */
export async function openBrowser() {
  const profile = mkdtempSync(join(tmpdir(), 'browser-check-'));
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

  const said = []; // what the console of every tab said, with the page it was said in
  const secrets = {};
  class Tab {
    calls = []; // the requests to the API and to the provider: "GET /api/... 200"
    static async open(context) {
      const { targetId } = await send('Target.createTarget', { url: 'about:blank', browserContextId: context });
      const { sessionId } = await send('Target.attachToTarget', { targetId, flatten: true });
      const tab = new this(); tab.id = sessionId; tabs.set(sessionId, tab);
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
      if (method === 'Log.entryAdded') said.push({ level: params.entry.level, text: params.entry.text, at: params.entry.url ?? '' });
      if (method === 'Runtime.exceptionThrown') said.push({ level: 'exception', text: params.exceptionDetails.exception?.description?.split('\n')[0] ?? params.exceptionDetails.text, at: '' });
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
    /** A key of the keyboard: "Enter" or "Tab". */
    async key(key) {
      const code = { Enter: 13, Tab: 9 }[key];
      await this.send('Input.dispatchKeyEvent', { type: 'keyDown', key, code: key, windowsVirtualKeyCode: code, ...(key === 'Enter' && { text: '\r' }) });
      await this.send('Input.dispatchKeyEvent', { type: 'keyUp', key, code: key, windowsVirtualKeyCode: code });
    }
    /** Types the account and the password in the page of the provider. */
    async type(person) {
      await until('the page of the provider', () => this.run('Boolean(document.querySelector("#password"))'));
      for (const [field, value] of [['#username', `${person}@example.test`], ['#password', secrets[person]]]) {
        await this.run(`document.querySelector('${field}').focus()`);
        await this.send('Input.insertText', { text: value });
      }
      await this.key('Enter');
    }
    async signIn(person) { await this.go('/'); await this.press('Sign in'); await this.type(person); await this.shows('Sign out'); }
    stored() { return this.run('JSON.stringify({ local: { ...localStorage }, session: { ...sessionStorage } })'); }
    /** Whether an address of the history of this tab has the ID token. */
    async hintInHistory() { return (await this.send('Page.getNavigationHistory')).entries.some(({ url }) => url.includes('id_token_hint')); }
    async savePicture(file, options) {
      const { data } = await this.send('Page.captureScreenshot', { format: 'png', ...options });
      writeFileSync(file, Buffer.from(data, 'base64'));
    }
  }

  /** What was said of the policy and thrown, checked: the violations of the script of the antivirus are counted apart. */
  function checkConsole() {
    const mine = (text) => text.replace(/kaspersky-labs\.com\/[^'" ]*/g, 'kaspersky-labs.com/<id>');
    const policy = said.filter(({ text }) => /Content Security Policy|violates/i.test(text)).map(({ text }) => mine(text));
    const others = policy.filter((text) => !text.includes('kaspersky-labs.com'));
    check('no violation of the policy but the ones of the antivirus of the machine', others.length === 0, { ofTheAntivirus: policy.length - others.length, others });
    const thrown = said.filter(({ level }) => level === 'exception').map(({ text }) => mine(text));
    check('no error thrown in a page', thrown.length === 0, thrown);
  }

  return {
    Tab,
    /** The passwords the page of the provider is typed with: the ones of the copy. */
    knows: (secret) => Object.assign(secrets, secret),
    person: async () => (await send('Target.createBrowserContext')).browserContextId,
    checkConsole,
    async close(error) {
      if (error) check(`stopped: ${error.message.split('\n')[0]}`, false, '');
      browser.kill();
      await sleep(1000);
      try { rmSync(profile, { recursive: true, force: true }); } catch { /* the browser still holds a file */ }
      console.log(failures ? `\n${failures} FAILED` : '\nALL PASSED');
      return failures ? 1 : 0;
    },
  };
}
