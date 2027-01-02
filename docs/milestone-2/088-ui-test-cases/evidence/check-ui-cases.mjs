// Compares docs/ui-test-cases.md with its sources: the states and walks of the prototype, the functional test cases and
// the roadmap. No package, no browser, no network.
// node docs/milestone-2/088-ui-test-cases/evidence/check-ui-cases.mjs [--page <file>]
// It proves that each sentence and amount of a case is drawn in its state, not that the steps are the right ones.
import { existsSync, readFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { runInNewContext } from 'node:vm';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '../../../..');
const clean = (text) => text.replace(/\r/g, '').replace(/^\uFEFF/, '');
const read = (path) => clean(readFileSync(join(root, path), 'utf8'));
const at = process.argv.indexOf('--page');
const page = at < 0 ? read('docs/ui-test-cases.md') : clean(readFileSync(resolve(process.argv[at + 1]), 'utf8'));

const differences = new Set();
const differ = (text) => differences.add(text);
const all = (text, pattern) => [...text.matchAll(pattern)];
const rows = (text) => text.split('\n').filter((line) => line.startsWith('|') && !/^\|[\s\-|]+$/.test(line))
  .map((line) => line.slice(1, line.lastIndexOf('|')).split(' | ').map((cell) => cell.trim()));
/** Both ways. Nothing read in the source is a difference, so a changed form of a source does not pass in silence. */
function compare(what, source, stated) {
  if (source.length === 0) differ(`${what}: nothing found in the source`);
  for (const one of source) if (!stated.includes(one)) differ(`${what}: ${one} is missing in the page`);
  for (const one of stated) if (!source.includes(one)) differ(`${what}: ${one} is in the page and not in the source`);
}
const id = (number) => `UT-${String(number).padStart(3, '0')}`;
/** "UT-001 to UT-008, UT-105" as the list of the identifiers. */
const ids = (text) => all(text.replace(/UT-(\d+) to UT-(\d+)/g, (_, from, to) =>
  Array.from({ length: to - from + 1 }, (_, i) => id(+from + i)).join(' ')), /UT-\d+/g).map((m) => m[0]);

// ---- the sources ----
const { STATES, MENUS, SWITCHES } = runInNewContext(`${read('docs/prototype/states.js')};({ STATES, MENUS, SWITCHES })`);
const textOf = (html) => html.replace(/<[^>]+>/g, ' ').replace(/\s+/g, ' ');
const drawn = Object.fromEntries(Object.entries(STATES).map(([name, one]) => [name, textOf(one.render())]));
const menuWords = ['Sign out', ...Object.values(MENUS).flatMap(([person, items]) => [person, ...items.map(([label]) => label)])];

const readme = read('docs/prototype/README.md');
const readmeStates = {};
const ofScreen = {};
let screen = null;
for (const line of readme.split('\n')) {
  screen = /^### `(\w+)`/.exec(line)?.[1] ?? (line.startsWith('### ') || line.startsWith('## ') ? null : screen);
  if (!screen) continue;
  if (line.startsWith('Not decided on every state:')) ofScreen[screen] = all(line, /#\d+/g).map((m) => m[0]);
  const row = /^\| `([\w-]+)` \| \w+ \| ([^|]+) \| (.*) \|$/.exec(line);
  if (row) readmeStates[row[1]] = { screen, flow: row[2].trim(), points: all(row[3], /(?:Not decided|Planned|Decided): ([^.]*)/g).flatMap((m) => all(m[1], /#\d+|PA-\d+/g).map((p) => p[0])) };
}
const walks = rows(readme.split('## Walks')[1]?.split('\n## ')[0] ?? '').slice(1)
  .flatMap((cells) => cells[1].split(';').map((walk) => all(walk, /`([\w-]+)`/g).map((m) => m[1])));

// The states of the options the owner did not choose, and the page of the identity provider, which is not of the application.
const notChosen = [
  ...SWITCHES.flatMap(({ chosen, options }) => options.filter(([, label]) => !label.startsWith(`${chosen}.`)).map(([name]) => name)),
  ...Object.entries(STATES).filter(([, one]) => one.decided?.some(([, why]) => why.includes('exists only if'))).map(([name]) => name),
];
const notOurs = ['signin-refused'];
const amountsOf = (text) => all(text, /\d+\.\d{2}/g).map((m) => m[0]).filter((amount) => amount !== '0.00');
const amounts = Object.fromEntries(all(read('docs/functional-test-cases.md'), /^\| (FT-\d+) \|.*$/gm).map((m) => [m[1], amountsOf(m[0])]));
const functional = Object.keys(amounts);
const roadmap = read('docs/roadmap.html');
const listed = all(/var ISSUES = (\[.*?\]);/.exec(roadmap)?.[1] ?? '', /"n":(\d+)/g).map((m) => +m[1]);
const closed = (/closed: \[([\d,\s]*)\]/.exec(roadmap)?.[1] ?? '').split(',').map(Number);

// ---- the page ----
const [body, traceability = ''] = page.split(/^## 7\. Traceability$/m);
const cases = [];
let section = null;
let intro = {};
for (const line of body.split('\n')) {
  if (line.startsWith('## 4. ')) section = 'menu';
  else if (line.startsWith('## ')) section = null;
  else section = /^### `(\w+)`/.exec(line)?.[1] ?? section;
  if (section && !line.startsWith('|')) intro[section] = `${intro[section] ?? ''} ${line}`;
  if (!line.startsWith('| UT-')) continue;
  const cells = rows(line)[0];
  if (cells.length !== 7 || cells.some((cell) => !cell)) differ(`fields: ${cells[0]} has not seven filled cells`);
  const [number, state = '', flow = '', data = '', steps = '', sees = '', test = ''] = cells;
  cases.push({ number, section, state, name: /^`([\w-]+)`$/.exec(state)?.[1], flow, data, steps, sees, test, line });
}
cases.forEach((one, i) => { if (one.number !== id(i + 1)) differ(`identifiers: ${one.number} where ${id(i + 1)} is expected`); });

const ofState = cases.filter((c) => c.section !== 'menu');
compare('states (prototype)', Object.keys(STATES), ofState.map((c) => c.name ?? c.state));
compare('states (README)', Object.keys(readmeStates), ofState.map((c) => c.name ?? c.state));
for (const name of new Set(ofState.map((c) => c.name))) if (ofState.filter((c) => c.name === name).length > 1) differ(`states: ${name} has two cases`);
compare('menus', Object.keys(MENUS).map((role) => `menu, ${role === 'admin' ? 'administrator' : role}`), cases.filter((c) => c.section === 'menu').map((c) => c.state));

const byName = Object.fromEntries(ofState.map((c) => [c.name, c]));
const COMPONENT = 'component \\(#\\d+\\)(?:, in `web/[\\w./-]+\\.spec\\.ts`)?';
const END_TO_END = 'end to end \\(#\\d+\\)(?:, in `web/e2e/[\\w./-]+\\.spec\\.ts`)?';
const TEST = new RegExp(`^(${COMPONENT}(; ${COMPONENT})?(; ${END_TO_END})?|${END_TO_END}|not automated: .+)$`);
for (const c of cases) {
  if (!TEST.test(c.test)) differ(`test: ${c.number}: "${c.test}"`);
  // A closed issue wrote its test: the row says the file, and one of its tests has the identifier of the case (the
  // end-to-end one names it in a comment of the step). An open one has no file.
  for (const [, kind, n, file] of all(c.test, /(component|end to end) \(#(\d+)\)(?:, in `([^`]+)`)?/g)) {
    if (!listed.includes(+n)) differ(`test: ${c.number}: #${n} is not in the roadmap`);
    if (closed.includes(+n) !== Boolean(file)) differ(`test: ${c.number}: #${n} is ${file ? 'open and names a file' : 'closed and names no file'}`);
    if (file && !existsSync(join(root, file))) differ(`test: ${c.number}: not found: ${file}`);
    else if (file && !new RegExp(kind === 'component' ? `\\bit\\(\\s*['"\`]${c.number} ` : `//.*\\b${c.number}\\b`).test(read(file))) differ(`test: ${c.number}: no test of ${file} has its identifier`);
  }
  for (const [ft] of all(c.line, /FT-\d+/g)) if (!functional.includes(ft)) differ(`data: ${c.number}: ${ft} is not a functional test case`);
  const automated = !c.test.startsWith('not automated');
  const named = all(c.line, /`([\w-]+)`/g).map((m) => m[1]).filter((name) => drawn[name]);
  const where = c.section === 'menu' ? menuWords : [c.name, ...named].map((name) => drawn[name] ?? '');
  const has = (texts, words) => texts.some((text) => text.includes(words));
  for (const [, words] of all(c.steps, /"([^"]+)"/g)) if (!has([...where, ...menuWords], words)) differ(`sentences: ${c.number}: no state of the row draws "${words}"`);
  // What is seen after a wait is of another state, which the cell names.
  const own = c.section === 'menu' ? menuWords : [c.name, ...all(c.sees, /`([\w-]+)`/g).map((m) => m[1])].map((name) => drawn[name] ?? '');
  for (const [, words] of all(c.sees, /"([^"]+)"/g)) if (!has(own, words)) differ(`sentences: ${c.number}: ${c.state} does not draw "${words}"`);
  for (const [amount] of all(c.sees, /R\$ \d+\.\d{2}/g)) if (!has(own, amount)) differ(`amounts: ${c.number}: ${c.state} does not draw ${amount}`);
  // A functional case given as the answer, and not only as the rule, agrees with at least one amount of the row.
  const answered = all(c.data.replace(/\(rule:[^)]*\)/g, ''), /FT-\d+/g).flatMap((m) => amounts[m[0]] ?? []);
  if (answered.length && amountsOf(c.sees).length && !amountsOf(c.sees).some((amount) => answered.includes(amount))) differ(`data: ${c.number}: its functional case answers ${answered.join(', ')}, and the row expects ${amountsOf(c.sees).join(', ')}`);
  if (c.section === 'menu' || !readmeStates[c.name]) continue;
  const source = readmeStates[c.name];
  if (c.section !== source.screen) differ(`screens: ${c.number}: ${c.name} is under ${c.section}`);
  const same = source.flow === 'section 3' ? /^section 3, SUC-\d\d$/.test(c.flow) : c.flow === source.flow;
  if (!same) differ(`flows: ${c.number}: "${c.flow}" and the README has "${source.flow}"`);
  for (const point of source.points) if (!c.line.includes(point) && !intro[c.section]?.includes(point)) differ(`open points: ${c.number} does not name ${point} of ${c.name}`);
  for (const point of ofScreen[c.section] ?? []) if (!intro[c.section]?.includes(`Not decided on every state: ${point}`)) differ(`open points: section ${c.section} does not name ${point}`);
  if (notChosen.includes(c.name) && automated) differ(`not chosen: ${c.number}: ${c.name} is of an option that was not chosen and is "${c.test}"`);
  if (!automated && !notChosen.includes(c.name) && !notOurs.includes(c.name)) differ(`test: ${c.number}: ${c.name} is not automated and is of the application`);
}

// A walk goes from a state to the next: the case of the next says where it comes from.
let steps = 0;
for (const walk of walks) {
  for (let i = 1; i < walk.length; i += 1) {
    const [from, to] = [byName[walk[i - 1]], byName[walk[i]]];
    if (!from || !to || [from, to].some((c) => c.test.startsWith('not automated'))) continue;
    steps += 1;
    if (!to.line.includes(`\`${from.name}\``)) differ(`walks: ${to.number} ${to.name} does not say that it is reached from \`${from.name}\``);
  }
}
if (steps === 0) differ('walks: nothing found in the source');

// The end-to-end path of section 5 and the column "Test" say the same.
const onPath = rows(body.split(/^## 5\. /m)[1]?.split(/^## /m)[0] ?? '').slice(1).flatMap((c) => ids(c[2] ?? '').map((n) => `${c[1]} ${n}`));
const marked = cases.flatMap((c) => all(c.test, /end to end \((#\d+)\)/g).map((m) => `${m[1]} ${c.number}`));
compare('end-to-end path', marked, [...new Set(onPath)]);

// ---- traceability and counts ----
const tables = rows(traceability);
const stated = (first) => tables.filter((c) => first.test(c[0])).flatMap((c) => ids(c[1]).map((n) => `${c[0]} -> ${n}`));
compare('trace, screens', cases.map((c) => `${c.section === 'menu' ? 'the menu' : `\`${c.section}\``} -> ${c.number}`), stated(/^(`\w+`|the menu)$/));
compare('trace, use cases', cases.flatMap((c) => all(c.flow, /SUC-\d+/g).map((m) => `${m[0]} -> ${c.number}`)), stated(/^SUC-\d+$/));
const issues = tables.filter((c) => /^#\d+$/.test(c[0]));
for (const [kind, column] of [['component', 1], ['end to end', 2]]) {
  compare(`trace, ${kind}`, cases.flatMap((c) => all(c.test, new RegExp(`${kind} \\((#\\d+)\\)`, 'g')).map((m) => `${m[1]} -> ${c.number}`)),
    issues.flatMap((c) => ids(c[column] ?? '').map((n) => `${c[0]} -> ${n}`)));
}
compare('trace, not automated', cases.filter((c) => c.test.startsWith('not automated')).map((c) => c.number), ids(tables.find((c) => c[0] === 'not automated')?.[1] ?? ''));

const count = (of) => cases.filter(of).length;
const counts = { cases: cases.length, screens: new Set(ofState.map((c) => c.section)).size, states: ofState.length, menu: cases.length - ofState.length,
  component: count((c) => c.test.includes('component (')), 'end to end': count((c) => c.test.includes('end to end (')), 'not automated': count((c) => c.test.startsWith('not automated')) };
for (const [what, number] of Object.entries(counts)) {
  const found = new RegExp(`(?:^Counts|;): ${what}: (\\d+)|; ${what}: (\\d+)`, 'm').exec(traceability);
  if (+(found?.[1] ?? found?.[2]) !== number) differ(`stated counts: ${what}: ${found?.[1] ?? found?.[2] ?? 'not'} stated, ${number} counted`);
}
if (!new RegExp(`^Counts by identifier: UT ${cases.length}$`, 'm').test(page)) differ('stated counts: Counts by identifier');
if (!page.includes(`each of the ${Object.keys(STATES).length} states`)) differ('stated counts: section 1');

for (const [, target] of all(page, /\]\(([^)\s#]+)/g)) if (!/^https?:/.test(target) && !existsSync(join(root, 'docs', target))) differ(`links: not found: ${target}`);

console.log(`in the sources: states ${Object.keys(STATES).length}, walk steps compared ${steps}, functional cases ${functional.length}`);
console.log(`cases: ${Object.entries(counts).map(([what, n]) => `${what} ${n}`).join(', ')}`);
console.log(`states of options not chosen: ${[...new Set(notChosen)].join(', ')}`);
for (const line of differences) console.log(`DIFFERENCE ${line}`);
console.log(`${differences.size} differences`);
process.exit(differences.size ? 1 : 0);
