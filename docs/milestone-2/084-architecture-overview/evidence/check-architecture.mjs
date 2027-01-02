// Compares docs/architecture.md with the code, in both directions. No package, no network, no running stack.
// node docs/milestone-2/084-architecture-overview/evidence/check-architecture.mjs [--page <file>]
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '../../../..');
const read = (path) => readFileSync(join(root, path), 'utf8').replace(/\r/g, '');
const at = process.argv.indexOf('--page');
const pageFile = at < 0 ? join(root, 'docs/architecture.md') : resolve(process.argv[at + 1]);

const differences = [];
const differ = (message) => differences.push(message);
const all = (text, pattern) => [...text.matchAll(pattern)];

/** Both ways. A reading that finds nothing is a difference, so a changed form of the code does not pass in silence. */
function compare(what, code, page) {
  if (code.length === 0) differ(`${what}: nothing found in the code`);
  for (const item of code) if (!page.includes(item)) differ(`${what}: in the code and not in the page: ${item}`);
  for (const item of page) if (!code.includes(item)) differ(`${what}: in the page and not in the code: ${item}`);
  page.filter((item, i) => page.indexOf(item) !== i).forEach((item) => differ(`${what}: twice in the page: ${item}`));
}

// ---- the code ----
const api = 'MotorcycleRental/src/MotorcycleRental.Api';
const controllers = [];
for (const file of readdirSync(join(root, api, 'Controllers'), { recursive: true }).map(String).filter((f) => f.endsWith('.cs'))) {
  const text = read(join(api, 'Controllers', file));
  const route = /\[Route\("([^"]+)"\)\]/.exec(text)?.[1];
  for (const [, verb, , path] of all(text, /\[Http(Get|Post|Put|Delete|Patch)(\("([^"]*)"\))?\]/g)) {
    controllers.push(`${verb.toUpperCase()} /${route}${path ? `/${path}` : ''}`);
  }
}
const mapped = [];
for (const [, call, argument] of all(read(`${api}/Program.cs`), /\bapp\.(Map\w*)\(\s*("[^"]*"|[\w.]*)/g)) {
  if (call === 'MapHealthChecks') mapped.push(`GET ${argument.slice(1, -1)}`);
  else if (call === 'MapGet' && /^\w+StateEndpoint\.Path$/.test(argument)) {
    mapped.push(`GET ${/Path = "([^"]+)"/.exec(read(`${api}/Health/${argument.slice(0, -'.Path'.length)}.cs`))?.[1]}`);
  } else if (call === 'MapPost' && /^\w+WebhookEndpoint\.Path$/.test(argument)) {
    mapped.push(`POST ${/Path = "([^"]+)"/.exec(read(`${api}/Webhooks/${argument.slice(0, -'.Path'.length)}.cs`))?.[1]}`);
  } else if (call === 'MapLiveUpdates') {
    for (const [, path] of all(read(`${api}/LiveUpdates/LiveEndpoints.cs`), /\w+Path = "([^"]+)"/g)) mapped.push(`GET ${path}`);
  } else if (call !== 'MapControllers') differ(`endpoints: a call of Program.cs that this script does not know: ${call}(${argument})`);
}
const endpoints = [...controllers, ...mapped];
const documented = all(read('MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ApiDocumentTests.cs'),
  /\[InlineData\("((?:GET|POST|PUT|DELETE|PATCH) [^"]+)", "\d+"/g).map((m) => m[1]);

const snapshot = read('MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Migrations/AppDbContextModelSnapshot.cs');
const blocks = snapshot.split(/modelBuilder\.Entity\("/).slice(1).map((text) => ({ entity: text.slice(0, text.indexOf('"')), text }));
const tableOf = {};
for (const { entity, text } of blocks) tableOf[entity] ??= /\bb\.ToTable\("(\w+)"/.exec(text)?.[1];
const columns = {};
const unique = [];
const foreignKeys = [];
for (const { entity, text } of blocks) {
  const table = tableOf[entity];
  columns[table] ??= [];
  for (const statement of text.split(';')) {
    const property = /\b(b\d?)\.Property<[^>]+>\("(\w+)"\)/.exec(statement);
    if (property) {
      // In an OwnsOne block a property with no column name is the key of the owner, not a column of its own.
      const column = /HasColumnName\("(\w+)"\)/.exec(statement)?.[1] ?? (property[1] === 'b' ? property[2] : null);
      if (column && !columns[table].includes(column)) columns[table].push(column);
    }
    if (/\.HasIndex\(/.test(statement) && /\.IsUnique\(\)/.test(statement)) {
      unique.push(`${table}.${/HasDatabaseName\("(\w+)"\)/.exec(statement)?.[1]}`);
    }
    const one = /\bb\.HasOne\("([\w.]+)"[\s\S]*?HasForeignKey\((?:"[\w.]+", )?"(\w+)"\)/.exec(statement);
    if (one) foreignKeys.push(`${tableOf[one[1]]} <- ${table}.${one[2]}`);
  }
}
const tables = Object.keys(columns);

const compose = read('MotorcycleRental/docker-compose.yml').split(/^services:\n/m)[1].split(/^(?=\S)/m)[0];
const services = all(compose, /^ {2}([\w-]+):\s*$/gm).map((m) => m[1]);
const records = readdirSync(join(root, 'docs/adr')).filter((f) => /^\d{4}-.*\.md$/.test(f) && !f.startsWith('0000'));
const qualities = all(read('docs/requirements-specification.md'), /^\| (NFR-\d+) \|/gm).map((m) => m[1]);
const roadmap = read('docs/roadmap.html');
const listed = all(/var ISSUES = (\[.*?\]);/.exec(roadmap)?.[1] ?? '', /"n":(\d+)/g).map((m) => +m[1]);
const closed = (/closed: \[([\d,\s]*)\]/.exec(roadmap)?.[1] ?? '').split(',').map(Number);

console.log(`endpoints in the code: ${endpoints.length} (${controllers.length} of controllers, ${mapped.length} of Program.cs)`);
console.log(`tables: ${tables.length}, unique indexes: ${unique.length}, foreign keys: ${foreignKeys.length}`);
console.log(tables.map((t) => `  ${t}: ${columns[t].join(', ')}`).join('\n'));
console.log(`services: ${services.length} (${services.join(', ')})`);
console.log(`decision records: ${records.length}, qualities: ${qualities.length}`);
if (!existsSync(pageFile)) {
  console.log('no page to compare');
  process.exit(1);
}

// ---- the page ----
const page = readFileSync(pageFile, 'utf8').replace(/\r/g, '');
const sections = {};
for (const part of page.split(/^## /m).slice(1)) sections[parseInt(part, 10)] = part;
const section = (n) => sections[n] ?? (differ(`section ${n}: not found`), '');
const rows = (text) => text.split('\n').filter((line) => line.startsWith('|') && !/^\|[\s\-|]+$/.test(line))
  .map((line) => line.slice(1, -1).split(/(?<!\\)\|/).map((cell) => cell.trim()));
const ticks = (text) => all(text ?? '', /`([^`]+)`/g).map((m) => m[1]);

const pageEndpoints = [];
for (const cells of rows(section(5))) {
  if (/^(GET|POST|PUT|DELETE|PATCH)$/.test(cells[0])) pageEndpoints.push(`${cells[0]} ${ticks(cells[1])[0]}`);
  else if (cells[0] !== 'Method' && !/#\d+/.test(cells.join(' '))) differ(`endpoints: a row with no path names no issue: ${cells.join(' | ')}`);
}
compare('endpoints', endpoints, pageEndpoints);

// An existing endpoint that cites a requirement not met yet names, in its row, an issue that brings what is missing.
const requirements = {};
for (const cells of rows(read('docs/requirements-specification.md'))) {
  if (/^FR-\d+$/.test(cells[0])) requirements[cells[0]] = { state: cells[4], issues: all(cells[5], /#\d+/g).map((m) => m[0]) };
}
if (Object.keys(requirements).length === 0) differ('requirements: nothing found in the specification');
for (const cells of rows(section(5)).filter((c) => /^(GET|POST|PUT|DELETE|PATCH)$/.test(c[0]))) {
  const cited = (cells[5] ?? '').replace(/FR-(\d+) to FR-(\d+)/g, (_, from, to) =>
    Array.from({ length: to - from + 1 }, (_, i) => `FR-${String(+from + i).padStart(2, '0')}`).join(' '));
  const named = all(cells.join(' '), /\bplanned \(([^)]*)\)/g).flatMap((m) => m[1].match(/#\d+/g) ?? []);
  for (const id of new Set(cited.match(/FR-\d+/g))) {
    const { state, issues } = requirements[id] ?? {};
    if (!state) differ(`requirements: ${id} is not in the specification`);
    else if (state !== 'Met' && !issues.some((issue) => named.includes(issue))) {
      differ(`requirements: ${cells[0]} ${cells[1]} cites ${id}, ${state}, and the row does not name ${issues.join(' or ')} as planned`);
    }
  }
}
compare('operations of the document tests', documented, controllers);

const dataRows = rows(section(4)).filter((cells) => /^`\w+`$/.test(cells[0]));
compare('tables', tables, dataRows.map((c) => ticks(c[0])[0]));
for (const cells of dataRows) {
  const table = ticks(cells[0])[0];
  compare(`columns of ${table} in the table`, columns[table] ?? [], ticks(cells[2]));
}
compare('unique indexes', unique, dataRows.flatMap((c) => ticks(c[3]).map((index) => `${ticks(c[0])[0]}.${index}`)));

const drawing = /```mermaid\nerDiagram\n([\s\S]*?)```/.exec(section(4))?.[1] ?? '';
const drawn = {};
for (const [, table, body] of all(drawing, /^\s*(\w+) \{\n([\s\S]*?)\n\s*\}/gm)) {
  drawn[table] = body.split('\n').map((line) => line.trim().split(/\s+/)[1]);
}
compare('tables of the drawing', tables, Object.keys(drawn));
for (const table of tables) compare(`columns of ${table} in the drawing`, columns[table], drawn[table] ?? []);
compare('foreign keys', foreignKeys, all(drawing, /^\s*(\w+) \|\|--o\{ (\w+) : "(\w+)"/gm).map((m) => `${m[1]} <- ${m[2]}.${m[3]}`));

compare('services', services, rows(section(3)).filter((c) => /^`[\w-]+`$/.test(c[0])).map((c) => ticks(c[0])[0]));
compare('decision records', records, all(section(6), /\]\(adr\/(\d{4}-[\w-]+\.md)\)/g).map((m) => m[1]));

const qualityRows = rows(section(7)).filter((c) => /^NFR-\d+$/.test(c[0]));
compare('qualities', qualities, qualityRows.map((c) => c[0]));
const states = { addressed: 0, planned: 0, open: 0 };
for (const [id, how, state] of qualityRows) {
  const word = /^(addressed|planned|open)\b/.exec(state ?? '')?.[1];
  if (!word) { differ(`qualities: ${id} has no state among addressed, planned and open`); continue; }
  states[word] += 1;
  if (word === 'addressed' && !/\]\(|`[^`]+\/[^`]*`/.test(how)) differ(`qualities: ${id} is addressed with no file and no link`);
  if (word === 'planned' && !/#\d+/.test(state)) differ(`qualities: ${id} is planned with no issue`);
}

// Every issue given as planned, in the form "planned (#1)" or "planned (#1 to #3)", is open and in the roadmap.
let planned = 0;
for (const [, inside] of all(page, /\bplanned \(([^)]*#\d+[^)]*)\)/g)) {
  const expanded = inside.replace(/#(\d+) to #(\d+)/g, (_, from, to) =>
    Array.from({ length: to - from + 1 }, (_, i) => `#${+from + i}`).join(' '));
  for (const [, number] of all(expanded, /#(\d+)/g)) {
    planned += 1;
    if (!listed.includes(+number)) differ(`planned issues: #${number} is not in the roadmap`);
    else if (closed.includes(+number)) differ(`planned issues: #${number} is closed`);
  }
}
if (planned === 0) differ('planned issues: none found in the page');

for (const [, target] of all(page, /\]\(([^)\s]+)\)/g)) {
  const file = target.split('#')[0];
  if (/^https?:/.test(target) || !file) continue;
  if (!existsSync(join(root, 'docs', file))) differ(`links: not found: ${target}`);
}
for (const path of ticks(page.replace(/```[\s\S]*?```/g, ''))) {
  if (/^(MotorcycleRental|docs|infra|\.github)\//.test(path) && !existsSync(join(root, path))) differ(`paths: not found: ${path}`);
}

const counts = {
  services: services.length, endpoints: endpoints.length, 'endpoints of controllers': controllers.length,
  tables: tables.length, 'unique indexes': unique.length, 'foreign keys': foreignKeys.length,
  'decision records': records.length, qualities: qualities.length, ...states,
};
const stated = all(section(10), new RegExp(`\\b(${Object.keys(counts).join('|')}): (\\d+)`, 'g'));
for (const [, what, number] of stated) {
  if (+number !== counts[what]) differ(`stated counts: ${what}: ${number} stated, ${counts[what]} counted`);
}
for (const what of Object.keys(counts)) if (!stated.some((s) => s[1] === what)) differ(`stated counts: ${what} is not stated`);

console.log(`endpoints: ${endpoints.length} in the code, ${pageEndpoints.length} in the page`);
console.log(`operations of the document tests: ${documented.length}${documented.length === controllers.length ? ', the same' : ''}`);
console.log(`tables: ${tables.length} and ${dataRows.length}; unique indexes: ${unique.length}; foreign keys: ${foreignKeys.length}`);
console.log(`services: ${services.length}; decision records: ${records.length}; qualities: ${qualities.length} and ${qualityRows.length}`);
console.log(`addressed: ${states.addressed}, planned: ${states.planned}, open: ${states.open}; planned issues mentioned: ${planned}`);
for (const line of differences) console.log(`DIFFERENCE ${line}`);
console.log(`${differences.length} differences`);
process.exit(differences.length ? 1 : 0);
