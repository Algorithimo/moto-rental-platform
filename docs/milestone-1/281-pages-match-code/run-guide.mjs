// Reads the requests and the answers of the guide of the API, sends each request and compares.
// usage: node run-guide.mjs <guide.md> <base url> <api log> <database container> <address of docs/tools/test-issuer.mjs>
import { readFileSync } from 'node:fs';
import { execFileSync } from 'node:child_process';

const [guide, base, log, db, issuer] = process.argv.slice(2);
const lines = readFileSync(guide, 'utf8').replace(/\r/g, '').split('\n');
const steps = [];
for (let i = 0; i < lines.length; i++) {
  const run = lines[i].match(/^<!-- run: (.*) -->$/);
  if (run) steps.push({ run: run[1] });
  if (lines[i] !== '```http') continue;
  const line = i + 2, block = [];
  while (lines[++i] !== '```') block.push(lines[i]);
  const blank = block.indexOf('');
  const head = blank < 0 ? block : block.slice(0, blank);
  const part = { line, first: head[0], headers: head.slice(1).map(h => h.split(/: (.*)/).slice(0, 2)), body: blank < 0 ? '' : block.slice(blank + 1).join('\n') };
  if (part.first.startsWith('HTTP ')) steps.at(-1).answer = part;
  else steps.push({ request: part });
}

const token = async role => (await fetch(`${issuer}/token?role=${role}`)).text();
const values = { tokenDoAdministrador: await token('admin'), tokenDoEntregador: await token('driver') };
const day = (d, n) => new Date(Date.parse(d + 'T00:00:00Z') + n * 864e5).toISOString().slice(0, 10);
const fill = text => text.replace(/\{(\w+)(?:\+(\d+))?\}/g, (all, name, n) =>
  !(name in values) ? all : n ? day(values[name], +n) : values[name]);

function compare(expected, actual, path, out) {
  if (expected === '...') { if (actual === undefined) out.push(`${path}: missing`); return; }
  if (typeof expected === 'string') {
    // a name not seen yet takes its value from this answer
    const first = expected.match(/^\{(\w+)\}(T00:00:00)?$/);
    if (first && !(first[1] in values) && typeof actual === 'string')
      values[first[1]] = actual.slice(0, actual.length - (first[2] ?? '').length);
    expected = fill(expected);
  }
  if (expected && typeof expected === 'object' && actual && typeof actual === 'object' && Array.isArray(expected) === Array.isArray(actual)) {
    for (const key of new Set([...Object.keys(expected), ...Object.keys(actual)])) {
      if (!(key in expected)) out.push(`${path}.${key}: not in the guide`);
      else compare(expected[key], actual[key], `${path}.${key}`, out);
    }
  } else if (expected !== actual) out.push(`${path}: guide ${JSON.stringify(expected)}, API ${JSON.stringify(actual)}`);
}

async function send(request) {
  const [method, path] = fill(request.first).split(' ');
  // as the guide says: every request takes the token of its section; the ones that show the header send what they show
  const headers = { Authorization: `Bearer {${path.startsWith('/api/admin') ? 'tokenDoAdministrador' : 'tokenDoEntregador'}}`, ...Object.fromEntries(request.headers) };
  headers.Authorization = fill(headers.Authorization);
  let body = request.body ? fill(request.body) : undefined;
  if (headers['Content-Type'] === 'multipart/form-data') {
    delete headers['Content-Type'];
    const [name, value] = body.split('=');
    body = new FormData();
    if (name === 'file') body.append(name, new Blob([Buffer.from(value.endsWith('.png') ? '89504e470d0a1a0a0000000d49484452' : 'ffd8ffe000104a464946', 'hex')]), value);
    else body.append(name, value);
  }
  let response = await fetch(base + path, { method, headers, body, signal: AbortSignal.timeout(60000) });
  if (response.status === 429) {
    console.log('429 from the limit of requests; waiting once');
    await new Promise(r => setTimeout(r, 1000 * (+response.headers.get('retry-after') || 60)));
    response = await fetch(base + path, { method, headers, body, signal: AbortSignal.timeout(60000) });
  }
  const text = await response.text();
  let json;
  try { json = JSON.parse(text); } catch { json = text; }
  return { status: response.status, headers: response.headers, json };
}

let requests = 0, sent = 0, different = 0;
for (const step of steps) {
  if (step.run) {
    const [, action, count, what] = step.run.match(/^([\w-]+)(?: (\d+) "(.*)")?$/);
    if (action === 'expect-log') {
      const found = readFileSync(log, 'utf8').split('\n').filter(l => l.includes(what)).length;
      console.log(`log: ${found} lines with "${what}" (the guide: ${count})`);
      if (found !== +count) different++;
    } else {
      execFileSync('docker', [action === 'stop-database' ? 'stop' : 'start', db], { timeout: 60000 });
      if (action === 'start-database') {
        for (let i = 0; ; i++) {
          try { execFileSync('docker', ['exec', db, 'pg_isready', '-q', '-h', '127.0.0.1', '-U', 'postgres'], { timeout: 10000 }); break; }
          catch (e) { if (i === 60) throw new Error('the database did not come back in 60 s'); await new Promise(r => setTimeout(r, 1000)); }
        }
      }
      console.log(action);
    }
    continue;
  }
  requests++;
  const { request, answer } = step;
  let differences, got;
  const until = Date.now() + (request.first.includes('/notifications') ? 30000 : 0);
  try {
    for (;;) {
      got = await send(request);
      differences = [];
      const status = +answer.first.split(' ')[1];
      if (got.status !== status) differences.push(`status: guide ${status}, API ${got.status}`);
      for (const [name, value] of answer.headers)
        if (got.headers.get(name) !== value) differences.push(`header ${name}: guide ${value}, API ${got.headers.get(name)}`);
      if (answer.body) compare(JSON.parse(answer.body), got.json, 'body', differences);
      if (!differences.length || Date.now() > until) break;
      await new Promise(r => setTimeout(r, 1000));
    }
    sent++;
  } catch (e) { differences = [`no answer: ${e.message}`]; }
  console.log(`line ${request.line}: ${fill(request.first)} -> ${got?.status ?? '-'}${differences.length ? '' : ' as the guide'}`);
  if (differences.length) {
    different++;
    console.log(differences.map(d => `    ${d}`).join('\n'));
    console.log(`    API: ${JSON.stringify(got?.json)}`);
  }
}
console.log(`requests in the guide: ${requests}; sent: ${sent}; differences: ${different}`);
process.exitCode = different || sent !== requests ? 1 : 0;
