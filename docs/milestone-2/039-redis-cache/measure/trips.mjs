// Where the time of a list goes, one client: a relay between the API and PostgreSQL notes when each trip starts and
// ends, so the code measured is the one of the image. The idea and the protocol are the ones of
// docs/milestone-1/192-rental-creation-time/measure.mjs; here it is enough to tell trips apart by who speaks.
//   node trips.mjs <api> <path> [requests] [delay in ms to the database]
import net from 'node:net';

const [api, path, requests = '60', delay = '0'] = process.argv.slice(2);
const trips = [];
const now = () => performance.now();
const after = (ms, work) => { const due = now() + ms; const turn = () => (now() >= due ? work() : setImmediate(turn)); turn(); };

net.createServer(client => {
  const server = net.connect(5432, 'bench39-db');
  client.setNoDelay(true); server.setNoDelay(true);
  let trip = null, answered = true;
  client.on('data', chunk => {
    if (answered) { trip = { start: now(), end: 0, bytes: 0 }; trips.push(trip); answered = false; }
    if (+delay) after(+delay, () => server.write(chunk)); else server.write(chunk);
  });
  server.on('data', chunk => { trip.end = now(); trip.bytes += chunk.length; answered = true; client.write(chunk); });
  for (const [a, b] of [[client, server], [server, client]]) { a.on('error', () => b.destroy()); a.on('close', () => b.destroy()); }
}).listen(5432, '0.0.0.0');

for (let i = 0; !(await fetch(`${api}/health`).then(r => r.ok, () => false)); i++) {
  if (i === 60) throw new Error('the API does not answer');
  await new Promise(r => setTimeout(r, 500));
}
const median = v => { const s = [...v].sort((a, b) => a - b), m = s.length >> 1; return s.length % 2 ? s[m] : (s[m - 1] + s[m]) / 2; };
const samples = [];
for (let i = 0; i < +requests + 20; i++) {
  const from = trips.length, start = now();
  const response = await fetch(api + path, { headers: { Authorization: `Bearer ${process.env.TOKEN}` } });
  const size = (await response.arrayBuffer()).byteLength, end = now();
  if (response.status !== 200) throw new Error(`status ${response.status}`);
  const own = trips.slice(from);
  // the first 20 are warm-up; a request that also opened or reset a connection has another number of trips
  if (i >= 20) samples.push({ start, end, size, own, server: Number(/dur=([\d.]+)/.exec(response.headers.get('server-timing'))[1]) });
}
const same = samples.filter(s => s.own.length === 2);
const part = f => median(same.map(f)).toFixed(2);
console.log([path, `${same.length}/${samples.length}`, delay,
  part(s => s.own[0].start - s.start), part(s => s.own[0].end - s.own[0].start), part(s => s.own[1].start - s.own[0].end),
  part(s => s.own[1].end - s.own[1].start), part(s => s.end - s.own[1].end), part(s => s.end - s.start), part(s => s.server),
  same[0]?.own[1].bytes, same[0]?.size].join('\t'));
process.exit(0);
