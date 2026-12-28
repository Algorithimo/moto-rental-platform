// Time the server spends on bodies of the largest size accepted (issue #212, plan.md step 1).
// node measure.mjs <base url> [requests of each body in a round, default 30]
import { setTimeout as sleep } from 'node:timers/promises';

const url = `${process.argv[2]}/api/admin/motorcycles`;
const perRound = Number(process.argv[3] ?? 30);
const SIZE = 65536;

/** An object with a valid identifier, model and last year, no plate, the filler, and a note that completes the size. */
function body(filler) {
  const head = '{"identifier":"m212","model":"m212",';
  const tail = '"year":2024}';
  const note = (text) => `"note":"${text}",`;
  const room = SIZE - head.length - tail.length - note('').length;
  const repeated = filler ? filler.repeat(Math.floor(room / filler.length)) : '';
  const text = head + repeated + note('x'.repeat(room - repeated.length)) + tail;
  if (Buffer.byteLength(text) !== SIZE) throw new Error(`body of ${Buffer.byteLength(text)} bytes`);
  return text;
}

const bodies = {
  ordinary: body(''),
  control: body('"yeap":10,'),
  readable: body('"year":10,'),
  unreadable: body('"year":"",'),
  notText: body('"\\ud800":1,'),
};

async function send(name) {
  const response = await fetch(url, { method: 'POST', headers: { 'content-type': 'application/json' }, body: bodies[name] });
  const text = await response.text();
  const errors = response.status === 400 ? JSON.parse(text).errors : undefined;
  if (!errors || JSON.stringify(errors) !== '{"plate":["Plate is required"]}')
    throw new Error(`${name}: ${response.status} ${text.slice(0, 500)}`);
  const timing = /app;dur=([\d.]+)/.exec(response.headers.get('server-timing') ?? '');
  if (!timing) throw new Error(`${name}: no Server-Timing`);
  return Number(timing[1]);
}

const sorted = (values) => [...values].sort((a, b) => a - b);
const median = (values) => {
  const s = sorted(values);
  return (s[Math.floor((s.length - 1) / 2)] + s[Math.ceil((s.length - 1) / 2)]) / 2;
};
const p95 = (values) => sorted(values)[Math.ceil(values.length * 0.95) - 1];
const ms = (value) => value.toFixed(1);

const names = Object.keys(bodies);
for (let i = 0; i < 100; i++) for (const name of names) await send(name);

const rounds = [];
for (let round = 0; round < 3; round++) {
  const times = Object.fromEntries(names.map((name) => [name, []]));
  for (let i = 0; i < perRound; i++)
    for (const name of names) {
      times[name].push(await send(name));
      await sleep(200);
    }
  rounds.push(times);
}

console.log(`Requests of each body in a round: ${perRound}. Times in ms, from Server-Timing.\n`);
console.log('| Round | Body | Median | 95th percentile | Median - ordinary | Median - control |');
console.log('|---|---|---|---|---|---|');
rounds.forEach((times, round) => {
  for (const name of names)
    console.log(`| ${round + 1} | ${name} | ${ms(median(times[name]))} | ${ms(p95(times[name]))} | ` +
      `${ms(median(times[name]) - median(times.ordinary))} | ${ms(median(times[name]) - median(times.control))} |`);
});
console.log('\nRaw times, in the order sent:\n\n```');
rounds.forEach((times, round) => {
  for (const name of names) console.log(`round ${round + 1} ${name}: ${times[name].join(' ')}`);
});
console.log('```');
