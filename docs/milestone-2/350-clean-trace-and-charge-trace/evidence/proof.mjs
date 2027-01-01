// The checks C1 to C5 of #350 on the disposable copy that stack.sh writes. Run from the repository root:
//   node <this file> "$(cygpath -m <folder that stack.sh printed>)" <folder for the pictures>
// The passwords and the tokens are made here at random and not printed. It writes the ".env" of the copy and opens none.
import { execFileSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';
import { bash, check, localCopy, openBrowser, until } from '../../../tools/local-browser.mjs';

const [folder, pictures] = process.argv.slice(2).map((path) => resolve(path));
const api = 'http://127.0.0.1:48080';
const dashboard = 'http://localhost:48888';
const dashboardToken = randomBytes(24).toString('hex');
const controls = randomBytes(24).toString('hex');
process.env.TELEMETRY_DASHBOARD_TOKEN = dashboardToken;
process.env.PAYMENT_CONTROL_SECRET = controls;

const copy = localCopy(folder);
const docker = (...args) => copy.run('docker', args);
const compose = (...args) => docker('compose', ...args);
const sql = (query) => compose('exec', '-T', 'postgres', 'psql', '-U', 'postgres', '-d', 'motorcycle_rental_dev', '-t', '-A', '-c', query).trim();
const follow = (id) => execFileSync(bash, ['follow.sh', id], { cwd: copy.stack, encoding: 'utf8', env: { ...process.env, DASHBOARD_URL: dashboard } }).trimEnd();
const traceOf = (line) => /[0-9a-f]{32}/.exec(line)?.[0];

const token = async (person) => (await (await fetch('http://127.0.0.1:48180/realms/moto-rental/protocol/openid-connect/token', {
  method: 'POST', body: new URLSearchParams({ grant_type: 'password', client_id: 'moto-rental-cli', username: `${person}@example.test`, password: copy.secret[person] }),
})).json()).access_token;
async function call(person, method, path, body) {
  const headers = { authorization: `Bearer ${await token(person)}` };
  if (body && !(body instanceof FormData)) { headers['content-type'] = 'application/json'; body = JSON.stringify(body); }
  const answer = await fetch(api + path, { method, headers, body });
  const text = await answer.text();
  if (!answer.ok) throw new Error(`${method} ${path}: ${answer.status} ${text.slice(0, 300)}`);
  return { request: answer.headers.get('x-request-id'), data: JSON.parse(text).data };
}
const mode = async (to) => {
  const answer = await fetch('http://127.0.0.1:48091/mode', { method: 'PUT', headers: { authorization: `Bearer ${controls}` }, body: JSON.stringify({ mode: to }) });
  if (!answer.ok) throw new Error(`the controls answered ${answer.status}`);
};

copy.start('api', 'worker', 'keycloak', 'telemetry', 'payment-simulator');
const browser = await openBrowser();
let error;
try {
  await until('the API', async () => (await fetch(`${api}/health/ready`)).ok, 120);
  const tab = await browser.Tab.open(await browser.person());
  await tab.send('Emulation.setDeviceMetricsOverride', { width: 1500, height: 750, deviceScaleFactor: 1, mobile: false });
  // the text of the page, and of what is inside its web components
  const text = () => tab.run(`(() => { const of = (n) => n.nodeType === 3 ? n.textContent : n.nodeName === 'STYLE' || n.nodeName === 'SCRIPT' ? ''
    : [...(n.shadowRoot?.childNodes ?? []), ...n.childNodes].map(of).join(n.nodeName === 'TR' ? ' ' : '\\n');
    return of(document.body).split('\\n').map((l) => l.trim()).filter(Boolean).join('\\n'); })()`);
  const see = async (trace, picture) => {
    await sleep(7000); // a batch of spans leaves every 5 s
    await tab.go(`${dashboard}/traces/detail/${trace}`);
    await sleep(3000);
    await tab.savePicture(join(pictures, picture));
    const page = await text();
    console.log(`\n=== the dashboard, trace ${trace} (${picture})\n${page}\n===`);
    return page;
  };
  await tab.go(`${dashboard}/login`);
  const ready = () => tab.run('(() => { const field = document.querySelector("#token-text-field"); if (!field) return false; field.focus(); return true; })()');
  await until('the page that asks the token', ready);
  await sleep(2000); // the page is of Blazor: before it connects, what is typed is lost
  await ready();
  await tab.send('Input.insertText', { text: dashboardToken });
  const at = await tab.run('(() => { const r = document.querySelector("fluent-button[type=submit]").getBoundingClientRect(); return { x: r.x + r.width / 2, y: r.y + r.height / 2 }; })()');
  for (const type of ['mousePressed', 'mouseReleased']) await tab.send('Input.dispatchMouseEvent', { type, ...at, button: 'left', clickCount: 1 });
  await until('the sign-in', async () => !(await tab.url()).includes('/login'));

  const register = (plate) => call('admin', 'POST', '/api/admin/motorcycles', { identifier: plate, year: 2024, model: 'Proof', plate });
  const outbox = (trace) => sql(`select "Attempts" || ' ' || ("SentAt" is not null) || ' ' || coalesce("LastError", '-') from "OutboxMessages" where "TraceParent" like '00-${trace}-%'`);
  const stored = (motorcycle) => sql(`select count(*) from "MotorcycleEvents" where "MotorcycleId" = '${motorcycle}'`);

  console.log('## C1: the broker stopped');
  compose('stop', 'rabbitmq');
  const out = await register('PRF1A50');
  await until('two failed attempts', async () => Number(outbox(out.request).split(' ')[0]) >= 2, 120);
  console.log(`outbox, broker out: ${outbox(out.request)}`);
  const during = await see(out.request, 'c1-broker-out.png');
  check('while the broker is out the trace has the registration and no sending', during.includes('api/admin/motorcycles') && !during.includes('send MotorcycleCreatedEvent'));
  compose('start', 'rabbitmq');
  await until('the notification', async () => stored(out.data.id) === '1', 240);
  console.log(`outbox, broker back: ${outbox(out.request)}`);
  const after = await see(out.request, 'c1-broker-back.png');
  check('after it returns the trace has the sending, the handling and the insert',
    after.includes('send MotorcycleCreatedEvent') && after.includes('process MotorcycleCreatedEvent'));
  console.log('\n## C2: follow.sh of that motorcycle');
  const motorcycleLines = follow(out.data.id);
  console.log(motorcycleLines);
  check('the warnings of the attempts are listed in the trace of the registration',
    motorcycleLines.split('\n').filter((line) => line.includes('was not sent at attempt')).length >= 2 && motorcycleLines.includes(out.request));

  console.log('\n## C5: the confirmation of the broker lost (memory alarm: the publication is read only after it)');
  compose('exec', '-T', 'rabbitmq', 'rabbitmqctl', 'set_vm_memory_high_watermark', '0.000001');
  const lost = await register('PRF2A50');
  await until('a failed attempt', async () => Number(outbox(lost.request).split(' ')[0]) >= 1, 180);
  console.log(`outbox, alarm on: ${outbox(lost.request)}`);
  compose('exec', '-T', 'rabbitmq', 'rabbitmqctl', 'set_vm_memory_high_watermark', '0.4');
  await until('the sending marked', async () => outbox(lost.request).split(' ')[1].startsWith('t'), 240);
  await until('the notification', async () => stored(lost.data.id) === '1', 60);
  await sleep(5000);
  console.log(`outbox, alarm off: ${outbox(lost.request)}; notifications stored: ${stored(lost.data.id)}`);
  console.log(follow(lost.data.id));
  await see(lost.request, 'c5-confirmation-lost.png');

  console.log('\n## C3: the charges');
  const motorcycle = (await register('PRF3A50')).data;
  const driver = (await call('driver', 'POST', '/api/drivers', { name: 'Proof Driver', cnpj: '12345678000195', birthDate: '1990-05-15', cnhNumber: '12345678901', cnhType: 'A' })).data;
  const photo = new FormData();
  photo.append('file', new Blob([Buffer.from('\x89PNG\r\n\x1a\nproof', 'latin1')], { type: 'image/png' }), 'licence.png');
  await call('driver', 'POST', `/api/drivers/${driver.id}/cnh-image`, photo);
  const rentAndReturn = async () => {
    const rental = (await call('driver', 'POST', '/api/rentals', { motorcycleId: motorcycle.id, plan: 'Days7' })).data;
    await call('driver', 'POST', `/api/rentals/${rental.id}/return`, { returnDate: rental.expectedEndDate.slice(0, 10) });
    return rental.id;
  };
  const lineOf = (rental, ending) => until(`"${ending}" of ${rental}`, async () => follow(rental).split('\n').find((line) => line.includes('worker') && line.includes(ending)), 120);
  /** The trace of follow.sh that holds the line of the worker: the address above it. */
  const chargeTrace = (rental, line) => traceOf(follow(rental).split(line)[0].split('Trace ').pop());
  async function told(rental, ending, picture) {
    const line = await lineOf(rental, ending);
    console.log(`\n$ bash follow.sh ${rental}\n${follow(rental)}`);
    const trace = chargeTrace(rental, line);
    const page = await see(trace, picture);
    check(`${ending}: the trace listed by the id of the rental shows the call`, page.includes('ask for charge') && page.includes('PUT'), trace);
    return trace;
  }

  // Several at once: the returns wait while no worker runs, and one round claims them together
  compose('stop', 'worker');
  const together = [await rentAndReturn(), await rentAndReturn(), await rentAndReturn()];
  compose('start', 'worker');
  const traces = [];
  for (const [i, rental] of together.entries()) traces.push(await told(rental, 'accepted the charge', `c3-accepted-${i + 1}.png`));
  check('three charges asked for together have three traces', new Set(traces).size === 3, traces);

  await mode('refuse');
  await told(await rentAndReturn(), 'for good', 'c3-refused.png');
  await mode('normal');

  console.log('\n## C4: no connection and no answer in time, in the log of the container');
  compose('pause', 'payment-simulator');
  const silent = await rentAndReturn();
  await told(silent, 'no answer in', 'c4-no-answer.png');
  compose('unpause', 'payment-simulator');
  const file = join(copy.stack, 'docker-compose.yml');
  const whole = readFileSync(file, 'utf8');
  writeFileSync(file, whole.replace('Payments__Url: http://payment-simulator:8080', 'Payments__Url: http://payment-simulator:9'));
  compose('up', '--detach', '--no-deps', 'worker');
  await told(await rentAndReturn(), 'no connection (ConnectionRefused)', 'c4-no-connection.png');
  writeFileSync(file, whole);

  check('the log of the worker was read', compose('logs', '--no-log-prefix', 'worker').includes('TraceId:'));
} catch (e) { error = e; }
process.exitCode = await browser.close(error);
