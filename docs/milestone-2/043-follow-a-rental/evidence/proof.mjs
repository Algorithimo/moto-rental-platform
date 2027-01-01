// The operations of #43 on the disposable copy that stack.sh writes: starts it, then does what a reader would have done
// before following it: a motorcycle, a driver with the photo, a rental, its return and the confirmation of its charge;
// and a second rental whose confirmation is refused, for the numbers of /health/charges. Run from the repository root:
//   node <this file> "$(cygpath -m <folder that stack.sh printed>)"
// The passwords and the token are made here at random, kept in "run.json" of the copy, and not printed. It writes the
// ".env" of the copy and does not open one: init-env.sh and "docker compose" read it by themselves.
import { randomBytes } from 'node:crypto';
import { writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';
import { check, localCopy, until } from '../../../tools/local-browser.mjs';

const folder = process.argv[2];
const api = 'http://127.0.0.1:48080';
const dashboardToken = randomBytes(24).toString('hex');
const controls = randomBytes(24).toString('hex');
process.env.TELEMETRY_DASHBOARD_TOKEN = dashboardToken;
process.env.PAYMENT_CONTROL_SECRET = controls;

const copy = localCopy(folder);
writeFileSync(join(folder, 'run.json'), JSON.stringify({ dashboardToken, secret: copy.secret }), { mode: 0o600 });
copy.start('api', 'worker', 'keycloak', 'telemetry', 'payment-simulator');

const token = async (person) => {
  const answer = await fetch('http://127.0.0.1:48180/realms/moto-rental/protocol/openid-connect/token', {
    method: 'POST', body: new URLSearchParams({ grant_type: 'password', client_id: 'moto-rental-cli', username: `${person}@example.test`, password: copy.secret[person] }),
  });
  return (await answer.json()).access_token;
};
async function call(person, method, path, body) {
  const headers = { authorization: `Bearer ${await token(person)}` };
  if (body && !(body instanceof FormData)) { headers['content-type'] = 'application/json'; body = JSON.stringify(body); }
  const answer = await fetch(api + path, { method, headers, body });
  const text = await answer.text();
  console.log(`${method} ${path.replace(/[?].*/, '')} as ${person}: ${answer.status}, X-Request-ID ${answer.headers.get('x-request-id')}`);
  if (!answer.ok) throw new Error(text.slice(0, 300));
  return { request: answer.headers.get('x-request-id'), body: JSON.parse(text) };
}
const data = async (...of) => (await call(...of)).body.data ?? null;

await until('the API', async () => (await fetch(`${api}/health/ready`)).ok, 120);
const motorcycle = await data('admin', 'POST', '/api/admin/motorcycles', { identifier: 'i43-1', year: 2024, model: 'Proof', plate: 'PRF4A43' });
const driver = await data('driver', 'POST', '/api/drivers', { name: 'Proof Driver', cnpj: '12345678000195', birthDate: '1990-05-15', cnhNumber: '12345678901', cnhType: 'A' });
const photo = new FormData();
photo.append('file', new Blob([Buffer.from('\x89PNG\r\n\x1a\nproof', 'latin1')], { type: 'image/png' }), 'licence.png');
await data('driver', 'POST', `/api/drivers/${driver.id}/cnh-image`, photo);

async function rentAndReturn() {
  const rental = await data('driver', 'POST', '/api/rentals', { motorcycleId: motorcycle.id, plan: 'Days7' });
  await data('driver', 'POST', `/api/rentals/${rental.id}/return`, { returnDate: rental.expectedEndDate.slice(0, 10) });
  return rental.id;
}
const paid = await rentAndReturn();
await sleep(8000); // one read and not a poll: each read of the rental is a trace of its own
check('the charge is confirmed', (await data('driver', 'GET', `/api/rentals/${paid}`)).paymentStatus === 'Paid');
const charges = async () => (await call('admin', 'GET', '/health/charges')).body;
console.log(`/health/charges with the charge paid: ${JSON.stringify(await charges())}`);

const mode = await fetch('http://127.0.0.1:48091/mode', { method: 'PUT', headers: { authorization: `Bearer ${controls}` }, body: JSON.stringify({ mode: 'invalidSignature' }) });
check('the simulator signs with a secret that nobody has', mode.ok, mode.status);
const unconfirmed = await rentAndReturn();
await sleep(8000);
const first = await charges();
await sleep(5000);
const later = await charges();
console.log(`/health/charges with a confirmation refused: ${JSON.stringify(first)} and 5 s later ${JSON.stringify(later)}`);
check('one charge accepted and not confirmed, and its age grows', later.unconfirmed === 1 && later.waiting === 0 && later.oldestUnconfirmedAgeSeconds > first.oldestUnconfirmedAgeSeconds, later);

const ids = { motorcycle: motorcycle.id, rental: paid, unconfirmed };
writeFileSync(join(folder, 'ids.json'), JSON.stringify(ids));
console.log(JSON.stringify(ids));
