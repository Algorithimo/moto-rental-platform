// Where the time of POST /api/rentals goes (issue #192), seen from outside: a proxy between the API and PostgreSQL
// reads the messages of the protocol, so the code measured is the code that is published.
//
//   node measure.mjs proxy=5545 db=5544 api=http://127.0.0.1:5080 mode=seed  count=80 file=ids.json
//   node measure.mjs proxy=5545 db=5544 api=http://127.0.0.1:5080 mode=run   count=80 file=ids.json [first=5] [key=1] [delay=14] [pause=0] [text=1]
//
//   node measure.mjs proxy=5545 db=5544 delay=14 mode=relay      (only the proxy, for a measurement by k6)
//
// Since #29 one person is one driver: give in the variable ISSUER the address of docs/tools/test-issuer.mjs, which says
// how to start the API with it. Each pair has a person, kept in its file.
//
// Start the API with its connection string pointing to the proxy. "seed" registers motorcycles and drivers and keeps
// their identifiers; "run" creates one rental with each pair. The two are apart so that the first request of a fresh
// process can be a creation of a rental.
//
// A round trip is counted each time the application speaks after the database has spoken: what is sent together is one.
// "delay" holds what goes to the database for that many milliseconds, as the distance to another region would.
import net from 'node:net';
import { readFileSync, writeFileSync } from 'node:fs';
import { randomUUID } from 'node:crypto';

const args = Object.fromEntries(process.argv.slice(2).map(a => [a.slice(0, a.indexOf('=')), a.slice(a.indexOf('=') + 1)]));
const count = Number(args.count ?? 80), first = Number(args.first ?? 0), delay = Number(args.delay ?? 0), pause = Number(args.pause ?? 0);
const now = () => performance.now();
const trips = []; // { start, end, sql: [], rows, bytes, startup }

function label(sql) {
  const one = sql.replace(/\s+/g, ' ').trim();
  const table = /(?:FROM|INTO|UPDATE)\s+"(\w+)"/i.exec(one)?.[1] ?? '';
  const kind = /FOR UPDATE/.test(one) ? 'LOCK' : /^(\w+)/.exec(one)?.[1].toUpperCase() ?? '?';
  return ['BEGIN', 'COMMIT', 'SAVEPOINT', 'RELEASE', 'DISCARD', 'SET', 'ROLLBACK'].includes(kind) ? one.slice(0, 40) : `${kind} ${table}`;
}

/** Splits a stream of the protocol into messages; the first one of a client has no type byte. */
function reader(onMessage, startup) {
  let buffer = Buffer.alloc(0);
  return chunk => {
    buffer = Buffer.concat([buffer, chunk]);
    for (;;) {
      const head = startup.pending ? 0 : 1;
      if (buffer.length < head + 4) return;
      const size = head + buffer.readInt32BE(head);
      if (buffer.length < size) return;
      const message = buffer.subarray(0, size);
      buffer = buffer.subarray(size);
      if (head) onMessage(String.fromCharCode(message[0]), message.subarray(5));
      else {
        const code = message.readInt32BE(4);
        if (code === 80877103 || code === 80877104) startup.oneByte = true; else startup.pending = false;
        onMessage('startup', message);
      }
    }
  };
}

/** Waits without the coarse timer of the system: a few milliseconds are what is being simulated. */
function after(ms, work) {
  const due = now() + ms;
  const turn = () => (now() >= due ? work() : setImmediate(turn));
  turn();
}

net.createServer(client => {
  const server = net.connect(Number(args.db), '127.0.0.1');
  client.setNoDelay(true); server.setNoDelay(true);
  const startup = { pending: true, oneByte: false };
  let trip = null, answered = true;
  const fromClient = reader((type, body) => {
    if (type === 'startup') trip.startup = true;
    if (type === 'P') trip.sql.push(body.toString('utf8', body.indexOf(0) + 1, body.indexOf(0, body.indexOf(0) + 1)));
    if (type === 'Q') trip.sql.push(body.toString('utf8', 0, body.indexOf(0)));
  }, startup);
  const fromServer = reader(type => { if (type === 'D') trip.rows++; }, { pending: false });
  client.on('data', chunk => {
    if (answered) { trip = { start: now(), end: 0, sql: [], rows: 0, bytes: 0 }; trips.push(trip); answered = false; }
    fromClient(chunk);
    if (delay) after(delay, () => server.write(chunk)); else server.write(chunk);
  });
  server.on('data', chunk => {
    trip.end = now(); trip.bytes += chunk.length; answered = true;
    if (startup.oneByte) startup.oneByte = false; else fromServer(chunk);
    client.write(chunk);
  });
  for (const [a, b] of [[client, server], [server, client]]) { a.on('error', () => b.destroy()); a.on('close', () => b.destroy()); }
}).listen(Number(args.proxy), '0.0.0.0');
if (args.mode === 'relay') await new Promise(() => {});

const tokenOf = async person => (await fetch(`${process.env.ISSUER}/token?role=admin&role=driver&sub=${person}`)).text();

async function post(token, path, body, headers = {}) {
  const from = trips.length, start = now();
  const response = await fetch(args.api + path, { method: 'POST', headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}`, ...headers }, body: JSON.stringify(body) });
  const text = await response.text();
  const end = now();
  if (response.status !== 201) throw new Error(`${path}: ${response.status} ${text}`);
  return { data: JSON.parse(text).data, start, end, server: Number(/dur=([\d.]+)/.exec(response.headers.get('server-timing'))[1]), trips: trips.slice(from) };
}

/** A rental asks for the licence photo (#57): a whole PNG of one pixel. */
async function sendPhoto(token, driver) {
  const form = new FormData();
  form.append('file', new Blob([Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==', 'base64')], { type: 'image/png' }), 'licence.png');
  const response = await fetch(`${args.api}/api/drivers/${driver}/cnh-image`, { method: 'POST', headers: { Authorization: `Bearer ${token}` }, body: form });
  if (response.status !== 200) throw new Error(`licence photo: ${response.status} ${await response.text()}`);
}

const median = values => { const s = [...values].sort((a, b) => a - b); return s.length % 2 ? s[(s.length - 1) / 2] : (s[s.length / 2 - 1] + s[s.length / 2]) / 2; };
// the definition of k6, which measures NFR-16
const p95 = values => { const s = [...values].sort((a, b) => a - b), at = 0.95 * (s.length - 1), low = Math.floor(at); return s[low] + ((s[low + 1] ?? s[low]) - s[low]) * (at - low); };
const ms = value => value.toFixed(2).padStart(8);

for (let i = 0; ; i++) {
  if (await fetch(`${args.api}/health`).then(r => r.ok, () => false)) break;
  if (i === 120) throw new Error('the API does not answer');
  await new Promise(r => setTimeout(r, 500));
}

if (args.mode === 'seed') {
  const pairs = [];
  const run = String(Date.now() % 1e9).padStart(9, '0');
  for (let i = 0; i < count; i++) {
    const n = String(i).padStart(4, '0'), letter = () => String.fromCharCode(65 + Math.floor(Math.random() * 26));
    const person = `person-${run}-${n}`, token = await tokenOf(person);
    const motorcycle = await post(token, '/api/admin/motorcycles', { identifier: `M-${run}-${n}`, year: 2024, model: 'measured', plate: `${letter()}${letter()}${letter()}${Math.floor(Math.random() * 10)}${letter()}${String(i % 100).padStart(2, '0')}` });
    const driver = await post(token, '/api/drivers', { name: 'measured driver', cnpj: `1${run}${n}`, birthDate: '1990-05-15', cnhNumber: `${run.slice(2)}${n}`, cnhType: 'A' });
    await sendPhoto(token, driver.data.id);
    pairs.push({ motorcycleId: motorcycle.data.id, person });
  }
  writeFileSync(args.file, JSON.stringify(pairs));
  console.log(`${count} motorcycles and drivers stored`);
} else {
  const pairs = JSON.parse(readFileSync(args.file, 'utf8')).slice(0, count);
  const samples = [];
  for (const { motorcycleId, person } of pairs) {
    samples.push(await post(await tokenOf(person), '/api/rentals', { motorcycleId, plan: 'Days7' }, args.key ? { 'Idempotency-Key': randomUUID() } : {}));
    if (pause) await new Promise(r => setTimeout(r, pause));
  }
  const show = (title, sample) => {
    const work = sample.trips.filter(t => t.sql.length > 0);
    const opening = sample.trips.length - work.length;
    console.log(`${title}: server ${ms(sample.server)}  client ${ms(sample.end - sample.start)}  trips ${work.length}${opening ? ` + ${opening} that open a connection` : ''}`);
  };
  for (let i = 0; i < Math.min(first, samples.length); i++) show(`request ${String(i + 1).padStart(2)} of the process`, samples[i]);
  const warm = samples.slice(Number(args.skip ?? first));
  const shape = s => s.trips.map(t => t.sql.map(label).join(' ; ')).join('\n');
  const shapes = new Map();
  for (const s of warm) shapes.set(shape(s), [...(shapes.get(shape(s)) ?? []), s]);
  const [, same] = [...shapes].sort((a, b) => b[1].length - a[1].length)[0];
  console.log(`\n${warm.length} requests, ${same.length} with the trips below${args.key ? ', with an Idempotency-Key' : ''}; delay to the database ${delay} ms; medians in ms`);
  console.log(`   before |     trip | rows | bytes | what travels together`);
  for (let i = 0; i < same[0].trips.length; i++) {
    const before = median(same.map(s => s.trips[i].start - (i ? s.trips[i - 1].end : s.start)));
    const took = median(same.map(s => s.trips[i].end - s.trips[i].start));
    console.log(` ${ms(before)} | ${ms(took)} | ${String(same[0].trips[i].rows).padStart(4)} | ${String(same[0].trips[i].bytes).padStart(5)} | ${i + 1}. ${same[0].trips[i].sql.map(label).join(' ; ')}`);
    if (args.text) for (const sql of same[0].trips[i].sql) console.log(`            ${sql.replace(/\s+/g, ' ').trim()}`);
  }
  console.log(` ${ms(median(same.map(s => s.end - s.trips.at(-1).end)))} |          |      |       | after the last trip, until the client has the answer`);
  const inTrips = median(same.map(s => s.trips.reduce((sum, t) => sum + t.end - t.start, 0)));
  console.log(`in trips ${ms(inTrips)}   outside them ${ms(median(same.map(s => s.end - s.start - s.trips.reduce((sum, t) => sum + t.end - t.start, 0))))}   server time: median ${ms(median(warm.map(s => s.server)))}, p95 ${ms(p95(warm.map(s => s.server)))}, max ${ms(Math.max(...warm.map(s => s.server)))}`);
}
process.exit(0);
