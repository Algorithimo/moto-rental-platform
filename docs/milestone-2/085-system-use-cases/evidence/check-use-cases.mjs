// Compares docs/system-use-cases.md with its sources: business use cases, requirements, the controllers, the
// sentences of the code and the roadmap. No package, no network, no running stack.
// node docs/milestone-2/085-system-use-cases/evidence/check-use-cases.mjs [--page <file>]
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '../../../..');
const read = (path) => readFileSync(join(root, path), 'utf8').replace(/\r/g, '').replace(/^\uFEFF/, '');
const at = process.argv.indexOf('--page');
const pageFile = at < 0 ? join(root, 'docs/system-use-cases.md') : resolve(process.argv[at + 1]);

const differences = [];
const differ = (message) => differences.push(message);
const all = (text, pattern) => [...text.matchAll(pattern)];
const unique = (list) => [...new Set(list)].sort();
/** "FR-17 to FR-19, FR-33" as the list of the identifiers. */
const ids = (text, kind) => unique(all((text ?? '').replace(new RegExp(`${kind}-(\\d+) to ${kind}-(\\d+)`, 'g'),
  (_, from, to) => Array.from({ length: to - from + 1 }, (_, i) => `${kind}-${String(+from + i).padStart(2, '0')}`).join(' ')),
new RegExp(`(?<![A-Z])${kind}-\\d+`, 'g')).map((m) => m[0]));
const rows = (text) => text.split('\n').filter((line) => line.startsWith('|') && !/^\|[\s\-|]+$/.test(line))
  .map((line) => line.slice(1, -1).split(/(?<!\\)\|/).map((cell) => cell.trim()));
const endpointsIn = (text) => all(text ?? '', /`((?:GET|POST|PUT|DELETE|PATCH) \/[^`]*)`/g).map((m) => m[1]);
const issuesIn = (text) => all(text.replace(/#(\d+) to #(\d+)/g, (_, from, to) =>
  Array.from({ length: to - from + 1 }, (_, i) => `#${+from + i}`).join(' ')), /#(\d+)/g).map((m) => +m[1]);
/** The text of each "planned (...)" and "decided in ...". */
const openMarks = (text) => all(text, /\bplanned \(([^)]*)\)|\bdecided in (#\d+(?:(?:, | and | to )#\d+)*)/g).map((m) => m[1] ?? m[2]);
const isOpenChoice = (line) => openMarks(line).length > 0;

/** Both ways. A reading that finds nothing is a difference, so a changed form of a source does not pass in silence. */
function compare(what, source, page) {
  if (source.length === 0) differ(`${what}: nothing found in the source`);
  for (const item of source) if (!page.includes(item)) differ(`${what}: in the source and not in the page: ${item}`);
  for (const item of page) if (!source.includes(item)) differ(`${what}: in the page and not in the source: ${item}`);
}

// ---- the sources ----
const business = {};
for (const part of read('docs/business-use-cases.md').split(/^(?=##)/m)) {
  const id = /^### (UC-\d+) /.exec(part)?.[1];
  if (id) business[id] = ids(/^- \*\*Rules:\*\*(.*)$/m.exec(part)?.[1], 'BR');
}
const requirements = {};
for (const cells of rows(read('docs/requirements-specification.md'))) {
  if (/^FR-\d+$/.test(cells[0])) requirements[cells[0]] = { cases: ids(cells[2], 'UC'), state: cells[4], issues: issuesIn(cells[5]) };
}

const src = 'MotorcycleRental/src';
const sources = readdirSync(join(root, src), { recursive: true }).map(String)
  .filter((f) => f.endsWith('.cs') && !/(^|[\\/])(bin|obj)[\\/]/.test(f));
const actions = {};
for (const file of sources.filter((f) => /[\\/]Controllers[\\/]/.test(f))) {
  const text = read(join(src, file));
  const route = /\[Route\("([^"]+)"\)\]/.exec(text)?.[1];
  for (const [, verb, , path, attributes] of all(text, /\[Http(Get|Post|Put|Delete|Patch)(\("([^"]*)"\))?\]([\s\S]*?)public /g)) {
    actions[`${verb.toUpperCase()} /${route}${path ? `/${path}` : ''}`] = {
      declared: all(attributes, /StatusCodes\.Status(\d{3})/g).map((m) => m[1]),
      idempotent: attributes.includes('[Idempotent]'),
    };
  }
}
const health = [];
const program = read(`${src}/MotorcycleRental.Api/Program.cs`);
for (const [, path] of all(program, /\bapp\.MapHealthChecks\(\s*"([^"]+)"/g)) health.push(`GET ${path}`);
for (const [, name] of all(program, /\bapp\.MapGet\(\s*(\w+StateEndpoint)\.Path/g)) {
  health.push(`GET ${/Path = "([^"]+)"/.exec(read(`${src}/MotorcycleRental.Api/Health/${name}.cs`))?.[1]}`);
}
// The events of another system: no action of a controller, and its one refusal is written where it is answered
for (const [, name] of all(program, /\bapp\.MapPost\(\s*(\w+WebhookEndpoint)\.Path/g)) {
  const text = read(`${src}/MotorcycleRental.Api/Webhooks/${name}.cs`);
  actions[`POST ${/Path = "([^"]+)"/.exec(text)?.[1]}`] = { declared: all(text, /StatusCodes\.Status([45]\d{2})/g).map((m) => m[1]), idempotent: false };
}
const literals = unique(sources.flatMap((f) => read(join(src, f)).split('\n')
  .flatMap((line) => all(line, /"((?:[^"\\]|\\.)*)"/g).map((m) => m[1].replaceAll('{IdempotencyKey.Header}', 'Idempotency-Key')))));

const roadmap = read('docs/roadmap.html');
const listed = all(/var ISSUES = (\[.*?\]);/.exec(roadmap)?.[1] ?? '', /"n":(\d+)/g).map((m) => +m[1]);
const closed = (/closed: \[([\d,\s]*)\]/.exec(roadmap)?.[1] ?? '').split(',').map(Number);
if (literals.length === 0 || listed.length === 0 || health.length === 0) differ('sources: sentences, issues or health addresses not found');

console.log(`business use cases in the source: ${Object.keys(business).length}, functional requirements: ${Object.keys(requirements).length}`);
console.log(`endpoints of the controllers and of the events: ${Object.keys(actions).length}, health addresses: ${health.length}`);
if (!existsSync(pageFile)) {
  console.log('no page to compare');
  process.exit(1);
}

// ---- the page ----
const page = readFileSync(pageFile, 'utf8').replace(/\r/g, '');
const sections = {};
for (const part of page.split(/^## /m).slice(1)) sections[parseInt(part, 10)] = part;
const section = (n) => sections[n] ?? (differ(`section ${n}: not found`), '');
const tableRows = (text, first) => rows(text).filter((cells) => first.test(cells[0]));

const overview = Object.fromEntries(tableRows(section(2), /^SUC-\d+$/).map((c) => [c[0], { cases: ids(c[3], 'UC'), detailed: c[5] }]));
const brief = Object.fromEntries(tableRows(section(8), /^SUC-\d+$/)
  .map((c) => [c[0], { text: c.join(' | '), endpoints: endpointsIn(c[2]), rules: ids(c[3], 'BR'), needs: ids(c[4], 'FR') }]));

const FIELDS = ['Actor', 'Business use case', 'Requirements', 'Screen', 'Precondition', 'Endpoint', 'Main flow',
  'Alternative flows', 'Exceptions', 'Rules'];
const cards = {};
for (const part of page.split(/^(?=#{2,3} )/m)) {
  const id = /^### (SUC-\d+) /.exec(part)?.[1];
  if (!id) continue;
  if (cards[id]) differ(`cards: ${id} twice`);
  const fields = {};
  for (const block of part.split(/^(?=- \*\*)/m)) {
    const field = /^- \*\*([^*]+):\*\*/.exec(block);
    if (field) fields[field[1]] = block.slice(field[0].length).trim();
  }
  for (const name of FIELDS) if (!fields[name]) differ(`cards: ${id} has no ${name}`);
  for (const [name, letter] of [['Alternative flows', 'A'], ['Exceptions', 'E']]) {
    const found = all(fields[name] ?? '', new RegExp(`^\\s*- (${letter}\\d+)\\.`, 'gm')).map((m) => m[1]);
    if (found.some((label, i) => label !== `${letter}${i + 1}`)) differ(`labels: ${id} ${name}: ${found.join(', ')}`);
    if (found.length === 0 && !/^none\b/i.test(fields[name] ?? '')) differ(`labels: ${id} ${name}: neither a label nor "none"`);
  }
  cards[id] = {
    text: part, fields, endpoints: endpointsIn(fields.Endpoint), rules: ids(fields.Rules, 'BR'),
    needs: ids(fields.Requirements, 'FR'), cases: ids(fields['Business use case'], 'UC'),
  };
}
const every = { ...brief, ...cards };

compare('system use cases (overview against cards and section 8)', Object.keys(overview), [...Object.keys(cards), ...Object.keys(brief)]);
for (const [id, row] of Object.entries(overview)) {
  if (row.detailed !== (cards[id] ? 'yes' : 'no')) differ(`overview: ${id} says detailed "${row.detailed}"`);
  if (cards[id]) compare(`business use case of ${id}`, row.cases, cards[id].cases);
}

// Business use cases and requirements
const casesOf = (suc) => overview[suc]?.cases ?? [];
const ofCase = Object.fromEntries(Object.keys(business).map((uc) => [uc, Object.keys(overview).filter((s) => casesOf(s).includes(uc))]));
compare('business use cases', Object.keys(business), unique(Object.keys(overview).flatMap(casesOf)));
const covering = Object.fromEntries(Object.keys(requirements).map((fr) => [fr, Object.keys(every).filter((s) => every[s].needs.includes(fr))]));
const notCovered = ids(/^Requirements not covered:(.*)$/m.exec(section(10))?.[1], 'FR');
compare('functional requirements', Object.keys(requirements),
  unique([...Object.values(every).flatMap((s) => s.needs), ...notCovered]));
for (const [suc, { needs, text }] of Object.entries(every)) {
  for (const fr of needs) {
    const need = requirements[fr];
    if (!need) continue;
    if (!need.cases.some((uc) => casesOf(suc).includes(uc))) differ(`requirements: ${suc} cites ${fr}, of no business use case of it`);
    const named = openMarks(text).flatMap(issuesIn);
    if (need.state !== 'Met' && !need.issues.some((n) => named.includes(n))) {
      differ(`requirements: ${suc} cites ${fr}, ${need.state}, and names none of ${need.issues.map((n) => `#${n}`).join(', ')}`);
    }
  }
}
for (const [uc, rules] of Object.entries(business)) {
  const there = ofCase[uc].flatMap((s) => every[s]?.rules ?? []);
  for (const rule of rules) if (!there.includes(rule)) differ(`rules: ${rule} of ${uc} is in none of ${ofCase[uc].join(', ')}`);
}

// The tables of section 10
const pairs = (first) => tableRows(section(10), first).flatMap((c) => ids(c[1], 'SUC').map((s) => `${c[0].replaceAll('`', '')} -> ${s}`));
const expected = (entries) => entries.flatMap(([key, list]) => list.map((s) => `${key} -> ${s}`));
compare('section 10, business use cases', expected(Object.entries(ofCase)), pairs(/^UC-\d+$/));
compare('section 10, requirements', expected(Object.entries(covering)), pairs(/^FR-\d+$/));

// Endpoints
const used = unique(Object.values(every).flatMap((s) => s.endpoints));
compare('endpoints', Object.keys(actions), used);
compare('section 10, endpoints', expected(used.map((e) => [e, Object.keys(every).filter((s) => every[s].endpoints.includes(e))])),
  pairs(/^`(GET|POST|PUT|DELETE|PATCH) /));
for (const endpoint of unique(endpointsIn(page))) {
  if (!actions[endpoint] && !health.includes(endpoint)) differ(`endpoints: not in the code: ${endpoint}`);
}
for (const address of health) if (!endpointsIn(page).includes(address)) differ(`endpoints: health address not named: ${address}`);

// Statuses
const shared = all(section(3), /\b[45]\d\d\b/g).map((m) => m[0]);
if (shared.length === 0) differ('statuses: none in section 3');
for (const [id, card] of Object.entries(cards)) {
  const answered = (card.fields.Exceptions ?? '').split('\n').filter((line) => !isOpenChoice(line))
    .flatMap((line) => all(line.replace(/"[^"]*"/g, ''), /\b[45]\d\d\b/g).map((m) => m[0]));
  const declared = card.endpoints.flatMap((e) => actions[e]?.declared ?? []);
  if (card.endpoints.some((e) => actions[e]?.idempotent)) declared.push('422');
  for (const status of unique(declared.filter((s) => ['404', '409', '413'].includes(s)))) {
    if (!answered.includes(status)) differ(`statuses: ${id}: the code declares ${status} and no exception has it`);
  }
  for (const status of unique(answered)) {
    if (!declared.includes(status) && !shared.includes(status)) differ(`statuses: ${id}: ${status} is not declared by its endpoints`);
  }
}

// Sentences
let sentences = 0;
const quoted = [['section 3', section(3)], ...Object.entries(cards)
  .map(([id, c]) => [id, `${c.fields['Alternative flows']}\n${c.fields.Exceptions}`])];
for (const [where, text] of quoted) {
  for (const [, sentence] of all(text.split('\n').filter((line) => !isOpenChoice(line)).join('\n'), /"([^"\n]+)"/g)) {
    sentences += 1;
    const pattern = new RegExp(`^${sentence.split('…').map((p) => p.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')).join('.*')}$`);
    if (!literals.some((literal) => pattern.test(literal))) differ(`sentences: ${where}: not in the code: ${sentence}`);
  }
}
if (sentences === 0) differ('sentences: none found in the page');

// Open choices and issues
let marks = 0;
for (const number of openMarks(page).flatMap(issuesIn)) {
  marks += 1;
  if (!listed.includes(number)) differ(`planned issues: #${number} is not in the roadmap`);
  else if (closed.includes(number)) differ(`planned issues: #${number} is closed`);
}
if (marks === 0) differ('planned issues: none found in the page');

// Links, paths, counts
for (const [, target] of all(page, /\]\(([^)\s]+)\)/g)) {
  const file = target.split('#')[0];
  if (!/^https?:/.test(target) && file && !existsSync(join(root, 'docs', file))) differ(`links: not found: ${target}`);
}
for (const [, path] of all(page, /`((?:MotorcycleRental|docs|infra|\.github)\/[^`]+)`/g)) {
  if (!existsSync(join(root, path))) differ(`paths: not found: ${path}`);
}

const needs = Object.keys(requirements);
const detailedOne = needs.filter((fr) => covering[fr].some((s) => cards[s])).length;
const briefOnly = needs.filter((fr) => covering[fr].length && !covering[fr].some((s) => cards[s])).length;
const counts = {
  'system use cases': Object.keys(overview).length, detailed: Object.keys(cards).length, 'not detailed': Object.keys(brief).length,
  'business use cases': Object.keys(business).filter((uc) => ofCase[uc].length).length, requirements: needs.length,
  'by a detailed one': detailedOne, 'only by one not detailed': briefOnly, 'not covered': needs.length - detailedOne - briefOnly,
  endpoints: used.filter((e) => actions[e]).length, 'health addresses with no use case': health.length,
};
for (const [what, number] of Object.entries(counts)) {
  const stated = new RegExp(`(?:^|[;:] )${what}: (\\d+)`, 'im').exec(section(10))?.[1];
  if (stated === undefined) differ(`stated counts: ${what} is not stated`);
  else if (+stated !== number) differ(`stated counts: ${what}: ${stated} stated, ${number} counted`);
}
if (!new RegExp(`^Counts by identifier: SUC ${counts['system use cases']}$`, 'm').test(page)) differ('stated counts: Counts by identifier');

console.log(`system use cases: ${counts['system use cases']} (${counts.detailed} detailed, ${counts['not detailed']} not)`);
console.log(`business use cases: ${counts['business use cases']} of ${Object.keys(business).length}`);
console.log(`requirements: ${detailedOne + briefOnly} of ${needs.length} (${detailedOne} detailed, ${briefOnly} only not detailed, ${counts['not covered']} not covered)`);
console.log(`endpoints: ${counts.endpoints} of ${Object.keys(actions).length}, ${health.length} with no use case`);
console.log(`sentences checked: ${sentences}; planned or decided issues mentioned: ${marks}`);
console.log('recount for the use case points (main flow steps + alternative flows + exceptions of its system use cases):');
for (const uc of Object.keys(business)) {
  if (!ofCase[uc].length || ofCase[uc].some((s) => !cards[s])) continue;
  const count = (field, pattern) => ofCase[uc].reduce((sum, s) => sum + all(cards[s].fields[field] ?? '', pattern).length, 0);
  const parts = [count('Main flow', /^\s*\d+\. /gm), count('Alternative flows', /^\s*- A\d+\./gm), count('Exceptions', /^\s*- E\d+\./gm)];
  const total = parts[0] + parts[1] + parts[2];
  console.log(`  ${uc} (${ofCase[uc].join(', ')}): ${parts.join(' + ')} = ${total}, weight ${total <= 3 ? 5 : total <= 7 ? 10 : 15}`);
}
for (const line of differences) console.log(`DIFFERENCE ${line}`);
console.log(`${differences.length} differences`);
process.exit(differences.length ? 1 : 0);
