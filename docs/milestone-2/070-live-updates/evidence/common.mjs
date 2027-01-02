// What browser.mjs and measure.mjs of #70 share: the disposable copy, its API and database, and the tab of the checks.
// The ideas are the ones of docs/milestone-2/037-driver-return/evidence/browser.mjs. It reads no ".env".
import { spawn } from 'node:child_process';
import { randomBytes, randomUUID } from 'node:crypto';
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

import { API, localCopy, openBrowser, until } from '../../../tools/local-browser.mjs';

export async function session(copy) {
  if (!copy) throw new Error('usage: node <script> <folder of the copy>');
  const { stack, secret, run, admin, start, token } = localCopy(copy);
  const browser = await openBrowser();
  browser.knows(secret);

  const psql = ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'postgres', '-d', 'motorcycle_rental_dev', '-v', 'ON_ERROR_STOP=1'];
  const sql = (query) => run('docker', [...psql, '-tAc', query]).trim();

  /** One psql kept open, so that a write takes some milliseconds: "write" says when it was sent and when it was stored. */
  function openDatabase() {
    const program = spawn('docker', [...psql, '-qtA'], { cwd: stack, stdio: ['pipe', 'pipe', 'inherit'] });
    const waiting = new Map();
    let count = 0, read = '';
    program.stdout.on('data', (data) => {
      const lines = (read + data).split('\n');
      read = lines.pop();
      for (const line of lines) {
        waiting.get(line.trim())?.done(Date.now());
        waiting.delete(line.trim());
      }
    });
    program.on('exit', (code) => { for (const { fail } of waiting.values()) fail(new Error(`psql ended with ${code}`)); });
    return {
      async write(query) {
        const mark = `stored-${(count += 1)}`;
        const sent = Date.now();
        const stored = await new Promise((done, fail) => { waiting.set(mark, { done, fail }); program.stdin.write(`${query};\nselect '${mark}';\n`); });
        return { sent, stored };
      },
      close: () => program.stdin.end(),
    };
  }

  /** A request of a test person to the API of the copy; what is not a success stops the run. */
  async function api(person, method, path, body) {
    const form = body instanceof FormData;
    const answer = await fetch(`${API[0]}/api${path}`, {
      method,
      headers: { authorization: `Bearer ${await token(person)}`, 'idempotency-key': randomUUID(), ...(body && !form && { 'content-type': 'application/json' }) },
      body: form ? body : body && JSON.stringify(body),
    });
    if (!answer.ok) throw new Error(`${method} ${path}: ${answer.status}`);
    return (await answer.json().catch(() => null))?.data;
  }

  /** A driver with the photo of the licence, who can rent. */
  async function register(person, cnpj, cnhNumber) {
    const driver = await api(person, 'POST', '/drivers', { name: `Driver ${person}`, cnpj, birthDate: '1990-05-15', cnhNumber, cnhType: 'A' });
    const form = new FormData();
    form.append('file', new Blob([Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhWpOIQAAAABJRU5ErkJggg==', 'base64')]), 'licence.png');
    await api(person, 'POST', `/drivers/${driver.id}/cnh-image`, form);
    return driver.id;
  }

  /** A second driver, of the script only. */
  async function secondPerson() {
    secret.second = randomBytes(24).toString('hex');
    const username = 'second@example.test';
    await admin('/users', { method: 'POST', body: JSON.stringify({ username, email: username, firstName: 'Second', lastName: 'Driver', enabled: true, emailVerified: true, credentials: [{ type: 'password', value: secret.second, temporary: false }] }) });
    const [{ id }] = await admin(`/users?username=${username}&exact=true`);
    await admin(`/users/${id}/role-mappings/realm`, { method: 'POST', body: JSON.stringify([await admin('/roles/driver')]) });
  }

  class Tab extends browser.Tab {
    /** The errors of the console that are not a request that failed, and the preflights sent to the API. */
    errors = [];
    preflights = 0;
    heard(method, params) {
      if (method === 'Log.entryAdded' && params.entry.level === 'error' && params.entry.source !== 'network') this.errors.push(params.entry.text);
      if (method === 'Runtime.consoleAPICalled' && params.type === 'error') this.errors.push(params.args.map((a) => a.value ?? a.description).join(' '));
      if (method === 'Network.responseReceived' && params.type === 'Preflight') this.preflights += 1;
      super.heard(method, params);
    }
    said(selector) { return this.run(`[...document.querySelectorAll(${JSON.stringify(selector)})].map((e) => e.textContent.replace(/\\s+/g, ' ').trim())`); }
    /** Another screen by its address, with no load of the page: the tokens are in its memory. */
    visit(path) { return this.run(`history.pushState({}, '', ${JSON.stringify(path)}); dispatchEvent(new PopStateEvent('popstate'))`); }
    /** A tab of its own computer, signed in, on this screen. */
    static async at(person, path, shows) {
      const tab = await this.open(await browser.person());
      await tab.signIn(person);
      await tab.visit(path);
      await tab.shows(shows);
      return tab;
    }
  }

  return {
    browser, Tab, sql, openDatabase, api, register, secondPerson,
    run,
    /** Starts these services of the copy, with a higher limit of requests: every tab comes from the same address. */
    start(...services) {
      const file = join(stack, 'docker-compose.yml');
      const compose = readFileSync(file, 'utf8');
      // once: the copy is used again, and a key written twice is refused
      if (!compose.includes('RateLimit__PermitsPerMinute')) writeFileSync(file, compose.replace(/^( +)Swagger__Enabled: "true"$/m, '$&\n$1RateLimit__PermitsPerMinute: "1000"'));
      start(...services);
    },
    ready: () => until('the API', async () => (await fetch(`${API[0]}/health/ready`)).ok, 90),
  };
}
