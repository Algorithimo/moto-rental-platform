// Compares docs/collaborations.md with its sources: the architecture overview, the system use cases, ADR 0012, the
// interfaces and enumerations of the code and the roadmap. No package, no network, no running stack.
// It does not prove that the order of the calls is the one of the code: a person reads that.
// node docs/milestone-2/089-collaborations/evidence/check-collaborations.mjs [--page <file>]
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '../../../..');
const clean = (text) => text.replace(/\r/g, '').replace(/^\uFEFF/, '');
const read = (path) => clean(readFileSync(join(root, path), 'utf8'));
const at = process.argv.indexOf('--page');
const pageFile = at < 0 ? join(root, 'docs/collaborations.md') : resolve(process.argv[at + 1]);

const differences = [];
const differ = (message) => differences.push(message);
const all = (text, pattern) => [...text.matchAll(pattern)];
const unique = (list) => [...new Set(list)].sort();
const found = (text, pattern) => unique(all(text ?? '', pattern).map((m) => m[0]));
const rows = (text) => (text ?? '').split('\n').filter((line) => line.startsWith('|') && !/^\|[\s\-|:]+$/.test(line))
  .map((line) => line.slice(1, -1).split(/(?<!\\)\|/).map((cell) => cell.trim()));
const rowsOf = (text, first) => rows(text).filter((cells) => first.test(cells[0]));
/** The part of a text under a heading, until the next heading of the same or of a higher level. */
function under(text, heading) {
  const lines = (text ?? '').split('\n');
  const from = lines.findIndex((line) => heading.test(line));
  if (from < 0) return '';
  const level = lines[from].match(/^#+/)[0].length;
  const to = lines.findIndex((line, i) => i > from && /^#+ /.test(line) && line.match(/^#+/)[0].length <= level);
  return lines.slice(from, to < 0 ? lines.length : to).join('\n');
}

/** Both ways. A reading that finds nothing is a difference, so a changed form of a source does not pass in silence. */
function compare(what, source, page) {
  if (source.length === 0) differ(`${what}: nothing found in the source`);
  for (const item of source) if (!page.includes(item)) differ(`${what}: in the source and not in the page: ${item}`);
  for (const item of page) if (!source.includes(item)) differ(`${what}: in the page and not in the source: ${item}`);
}

// ---- the sources ----
const architecture = read('docs/architecture.md');
const parts = Object.fromEntries(rows(under(architecture, /^## 2\. /)).slice(1).map((c) => [c[0], c.at(-1)]));
const useCasesPage = read('docs/system-use-cases.md');
const overview = rowsOf(under(useCasesPage, /^## 2\. /), /^SUC-\d+$/);
const useCases = overview.map((c) => c[0]);
const actors = unique(overview.flatMap((c) => c[2].split(', ')));
const labels = [];
let exceptions = '';
for (const [id] of overview) {
  const card = under(useCasesPage, new RegExp(`^### ${id} `));
  labels.push(...all(card, /^\s*- ([AE]\d+)\./gm).map((m) => `${id} ${m[1]}`));
  exceptions += card.split(/^- \*\*Exceptions:\*\*/m)[1]?.split(/^- \*\*/m)[0] ?? '';
}
const statusesIn = (text) => found(text.replace(/"[^"]*"/g, ''), /\b[45]\d\d\b/g);
const statuses = statusesIn(under(useCasesPage, /^## 3\. /) + exceptions);

const record = read('docs/adr/0012-payment-events-and-live-updates.md');
const failures = rowsOf(record, /^F\d+$/).map((c) => c[0]);
const paymentStates = rowsOf(under(record, /^### The states/), /^`\w+`$/).map((c) => c[0].slice(1, -1));
const rentalStates = /enum RentalStatus\s*\{([^}]*)\}/.exec(read('MotorcycleRental/src/MotorcycleRental.Domain/Enums/RentalStatus.cs'))?.[1]
  .split(',').map((s) => s.trim()).filter(Boolean) ?? [];

const src = 'MotorcycleRental/src';
const code = readdirSync(join(root, src), { recursive: true }).map(String)
  .filter((f) => f.endsWith('.cs') && !/(^|[\\/])(bin|obj|Migrations)[\\/]/.test(f))
  .map((f) => ({ file: f.replaceAll('\\', '/'), text: read(join(src, f)) }));
const NOT_A_PORT = ['IDomainEvent']; // what an event is, not a way in or out
const ports = {};
for (const { file, text } of code) {
  const module = /^MotorcycleRental\.(Application|Domain)\//.exec(file)?.[1];
  if (!module) continue;
  for (const [, name] of all(text, /public interface (I\w+)/g)) if (!NOT_A_PORT.includes(name)) ports[name] = { module, by: [] };
}
for (const { text } of code) {
  for (const [, name, bases] of all(text, /\b(?:class|record) (\w+)(?:<[^>]*>)?(?:\([^)]*\))?\s*:\s*([^{;]+?)(?=\s+where\b|\s*\{)/g)) {
    for (const port of Object.keys(ports)) if (new RegExp(`\\b${port}\\b`).test(bases)) ports[port].by.push(name);
  }
}

const roadmap = read('docs/roadmap.html');
const listed = all(/var ISSUES = (\[.*?\]);/.exec(roadmap)?.[1] ?? '', /"n":(\d+)/g).map((m) => +m[1]);
const closed = (/closed: \[([\d,\s]*)\]/.exec(roadmap)?.[1] ?? '').split(',').map(Number);
for (const [what, list] of Object.entries({ parts: Object.keys(parts), 'use cases': useCases, actors, labels, issues: listed,
  ports: Object.keys(ports), 'failures of ADR 0012': failures })) {
  if (list.length === 0) differ(`sources: no ${what} found`);
}
console.log(`sources: parts ${Object.keys(parts).length}, actors ${actors.length}, system use cases ${useCases.length}, ports ${Object.keys(ports).length}, `
  + `states of a rental ${rentalStates.length}, states of a payment ${paymentStates.length}, failures of ADR 0012 ${failures.length}`);
if (!existsSync(pageFile)) {
  console.log('no page to compare');
  process.exit(1);
}

// ---- the page ----
const page = clean(readFileSync(pageFile, 'utf8'));
const section = (n) => under(page, new RegExp(`^## ${n}\\. `)) || (differ(`section ${n}: not found`), '');
const three = section(3);

const collaborations = {};
const participants = new Set();
for (const [, id] of all(three, /^### (COL-\d+) /gm)) {
  const text = under(three, new RegExp(`^### ${id} `));
  const uses = found(/^\*\*System use cases:\*\*(.*)$/m.exec(text)?.[1], /SUC-\d+/g);
  if (uses.length === 0) differ(`use cases: ${id} names none`);
  for (const field of ['Starts when', 'Ends when']) if (!text.includes(`**${field}:**`)) differ(`form: ${id} has no "${field}"`);
  if (!rows(text).some((c) => c[0] === 'At step')) differ(`form: ${id} has no table "If it stops here"`);
  const drawing = /```mermaid\n(sequenceDiagram[\s\S]*?)```/.exec(text)?.[1] ?? '';
  if (!/^\s*autonumber$/m.test(drawing)) differ(`drawings: ${id} has no sequence with autonumber`);
  if (/[#;]/.test(drawing)) differ(`drawings: ${id} has a "#" or a ";"`);
  const names = Object.fromEntries(all(drawing, /^\s*(?:participant|actor) (\w+) as (.+)$/gm).map((m) => [m[1], m[2].trim()]));
  for (const name of Object.values(names)) {
    participants.add(name);
    if (!(name in parts) && !actors.includes(name)) differ(`participants: ${id}: not a part nor an actor: ${name}`);
  }
  const messages = all(drawing, /^\s*(\w+)\s*(?:-{1,2}(?:>>|x|\))|-{1,2}>)\s*(\w+)\s*:/gm).map((m) => [m[1], m[2]]);
  for (const end of unique(messages.flat())) if (!names[end]) differ(`drawings: ${id}: ${end} is not declared`);
  const covered = messages.map(() => 0);
  const [steps, stops = ''] = text.split('**If it stops here**');
  for (const [after] of rowsOf(stops, /^\d+$/)) if (!messages[after - 1]) differ(`failures: ${id}: after step ${after}, which the drawing has not`);
  for (const [range, state, where] of rowsOf(steps, /^\d+( to \d+)?$/)) {
    const [from, to = from] = range.split(' to ').map(Number);
    if (!/^(exists|planned \(#\d+(, #\d+)*\))$/.test(state)) differ(`steps: ${id} ${range}: state "${state}"`);
    for (let n = from; n <= to; n++) {
      if (!messages[n - 1]) { differ(`steps: ${id} ${range}: the drawing has no message ${n}`); continue; }
      covered[n - 1] += 1;
      for (const end of messages[n - 1]) {
        if (state === 'exists' && parts[names[end]]?.startsWith('planned')) differ(`steps: ${id} ${n}: "exists" and ${names[end]} is planned`);
      }
    }
    const files = all(where ?? '', /`((?:MotorcycleRental|docs|web)\/[^`]+)`/g).map((m) => m[1]);
    if (state === 'exists' && files.length === 0) differ(`steps: ${id} ${range}: "exists" with no file`);
  }
  covered.forEach((times, i) => { if (times !== 1) differ(`steps: ${id}: message ${i + 1} is in ${times} ranges`); });
  collaborations[id] = { uses, names: Object.values(names) };
}
const ids = Object.keys(collaborations);
if (ids.length === 0) differ('collaborations: none found');

// Use cases: each in a collaboration or left out, never both
const inOne = unique(ids.flatMap((id) => collaborations[id].uses));
const leftOut = rowsOf(under(three, /^### Left out/), /^SUC-\d+$/).map((c) => c[0]);
for (const id of leftOut) if (inOne.includes(id)) differ(`use cases: ${id} is in a collaboration and left out`);
compare('system use cases', useCases, unique([...inOne, ...leftOut]));

// Section 7 says the same as section 3
const seven = section(7);
const pairs = (first, kind) => unique(rowsOf(seven, first).flatMap((c) => found(c[1], kind).map((v) => `${c[0]} -> ${v}`)));
compare('section 7, collaborations', unique(ids.flatMap((id) => collaborations[id].uses.map((s) => `${id} -> ${s}`))), pairs(/^COL-\d+$/, /SUC-\d+/g));
compare('section 7, use cases', useCases, rowsOf(seven, /^SUC-\d+$/).map((c) => c[0]));
for (const [id, cell] of rowsOf(seven, /^SUC-\d+$/)) {
  const there = ids.filter((c) => collaborations[c].uses.includes(id));
  const says = found(cell, /COL-\d+/g);
  if (there.join() !== says.join() || (there.length === 0) !== /^left out: ./.test(cell)) differ(`section 7: ${id} says "${cell}"`);
}
const partRows = Object.fromEntries(rowsOf(seven, /./).filter((c) => c[0] in parts).map((c) => [c[0], found(c[1], /COL-\d+/g)]));
compare('section 7, parts', Object.keys(parts), Object.keys(partRows));
for (const [part, says] of Object.entries(partRows)) {
  const there = ids.filter((c) => collaborations[c].names.includes(part));
  if (there.join() !== says.join()) differ(`section 7, part ${part}: drawn in ${there.join(', ') || 'none'}`);
}

// Ports, both ways
const table = Object.fromEntries(rowsOf(section(2), /^`I\w+`$/).map((c) => [c[0].slice(1, -1), c]));
compare('ports', Object.keys(ports), Object.keys(table));
for (const [name, port] of Object.entries(ports)) {
  const row = table[name];
  if (!row) continue;
  if (row[1] !== port.module) differ(`ports: ${name} is of ${port.module}, not of ${row[1]}`);
  compare(`ports: what implements ${name}`, unique(port.by), found(row[3], /(?<=`)\w+(?=`)/g));
}

// States, statuses, failures, labels
const statesOf = (heading) => rowsOf(under(section(4), heading), /^`\w+`$/).map((c) => c[0].slice(1, -1));
compare('states of a rental', rentalStates, statesOf(/^### Rental/));
compare('states of a payment', paymentStates, statesOf(/^### Payment/));
compare('statuses of section 5', statuses, statusesIn(section(5)));
const cited = found(three, /\bF\d+\b/g);
compare('failures of ADR 0012', failures, cited);
for (const label of found(page, /SUC-\d+ [AE]\d+/g)) if (!labels.includes(label)) differ(`labels: not in the cards: ${label}`);
for (const bare of found(three.replace(/SUC-\d+ [AE]\d+/g, ''), /\b[AE]\d+\b/g)) differ(`labels: ${bare} with no use case`);

// Methods and addresses
const address = /\b(GET|POST|PUT|DELETE|PATCH)`?(?: \| | )`?(\/[\w\-/{}.]*[\w}])/g;
const known = all(architecture, address).map((m) => `${m[1]} ${m[2]}`);
for (const [, verb, path] of all(page, address)) {
  if (!known.includes(`${verb} ${path}`)) differ(`addresses: not in the architecture overview: ${verb} ${path}`);
}

// Open choices and issues
const marks = all(page, /\bplanned \(([^)]*)\)|\bdecided in (#\d+(?:(?:, | and )#\d+)*)/g).flatMap((m) => all(m[1] ?? m[2], /#(\d+)/g).map((n) => +n[1]));
if (marks.length === 0) differ('planned issues: none found in the page');
for (const number of unique(marks)) {
  if (!listed.includes(number)) differ(`planned issues: #${number} is not in the roadmap`);
  else if (closed.includes(number)) differ(`planned issues: #${number} is closed`);
}

// Links, paths, counts
for (const [, target] of all(page, /\]\(([^)\s]+)\)/g)) {
  const file = target.split('#')[0];
  if (!/^https?:/.test(target) && file && !existsSync(join(root, 'docs', file))) differ(`links: not found: ${target}`);
}
for (const [, path] of all(page, /`((?:MotorcycleRental|docs|web|infra|\.github)\/[^`]+)`/g)) {
  if (!existsSync(join(root, path))) differ(`paths: not found: ${path}`);
}
const counts = {
  collaborations: ids.length, 'system use cases': useCases.length, 'in a collaboration': inOne.length, 'left out': leftOut.length,
  ports: Object.keys(table).length, 'states of a rental': statesOf(/^### Rental/).length,
  'states of a payment': statesOf(/^### Payment/).length, 'failures of ADR 0012 cited': cited.length,
};
for (const [what, number] of Object.entries(counts)) {
  const stated = new RegExp(`(?:^Counts: |; )${what}: (\\d+)`, 'm').exec(seven)?.[1];
  if (stated === undefined) differ(`stated counts: ${what} is not stated`);
  else if (+stated !== number) differ(`stated counts: ${what}: ${stated} stated, ${number} counted`);
}
if (!new RegExp(`^Counts by identifier: COL ${ids.length}$`, 'm').test(seven)) differ('stated counts: Counts by identifier');

console.log(`collaborations: ${ids.length}`);
console.log(`system use cases: ${useCases.length} (${inOne.length} in a collaboration, ${leftOut.length} left out)`);
console.log(`participants: ${participants.size} (${[...participants].sort().join(', ')})`);
console.log(`ports: ${counts.ports}; states: ${counts['states of a rental']} of a rental, ${counts['states of a payment']} of a payment; failures cited: ${cited.length}`);
console.log(`planned or decided issues mentioned: ${marks.length} (${unique(marks).map((n) => `#${n}`).join(' ')})`);
for (const line of differences) console.log(`DIFFERENCE ${line}`);
console.log(`${differences.length} differences`);
process.exit(differences.length ? 1 : 0);
