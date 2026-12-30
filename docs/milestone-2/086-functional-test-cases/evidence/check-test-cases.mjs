// Compares docs/functional-test-cases.md with its sources: the flows of the system use cases, the requirements, the
// tests, the sentences of the code, the risks and the roadmap. No package, no network, no running stack.
// node docs/milestone-2/086-functional-test-cases/evidence/check-test-cases.mjs [--page <file>] [--pointers]
// It proves that a pointer exists and holds the sentences, not that the test proves the flow: --pointers prints, for each
// case, what its tests assert, to be read by a person.
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '../../../..');
const clean = (text) => text.replace(/\r/g, '').replace(/^\uFEFF/, '');
const read = (path) => clean(readFileSync(join(root, path), 'utf8'));
const at = process.argv.indexOf('--page');
const pageFile = at < 0 ? join(root, 'docs/functional-test-cases.md') : resolve(process.argv[at + 1]);

const differences = [];
const differ = (message) => differences.push(message);
const all = (text, pattern) => [...text.matchAll(pattern)];
const unique = (list) => [...new Set(list)].sort();
/** "FT-001 to FT-011, FT-020" as the list of the identifiers. */
const ids = (text, kind) => unique(all((text ?? '').replace(new RegExp(`${kind}-(\\d+) to ${kind}-(\\d+)`, 'g'),
  (_, from, to) => Array.from({ length: to - from + 1 }, (_, i) => `${kind}-${String(+from + i).padStart(from.length, '0')}`).join(' ')),
new RegExp(`(?<![A-Z])${kind}-\\d+`, 'g')).map((m) => m[0]));
const rows = (text) => text.split('\n').filter((line) => line.startsWith('|') && !/^\|[\s\-|]+$/.test(line))
  .map((line) => line.slice(1, line.lastIndexOf('|')).split(/(?<!\\)\|/).map((cell) => cell.trim()));
const tableRows = (text, first) => rows(text).filter((cells) => first.test(cells[0]));
const issuesIn = (text) => all(text.replace(/#(\d+) to #(\d+)/g, (_, from, to) =>
  Array.from({ length: to - from + 1 }, (_, i) => `#${+from + i}`).join(' ')), /#(\d+)/g).map((m) => +m[1]);
/** The issues of each "planned (...)" and "decided in ...". */
const openIssues = (text) => unique(all(text, /\bplanned \(([^)]*)\)|\bdecided in (#\d+(?:(?:, | and | to )#\d+)*)/g)
  .flatMap((m) => issuesIn(m[1] ?? m[2])));
const sectionsOf = (text) => Object.fromEntries(text.split(/^## (?=\d)/m).slice(1).map((part) => [parseInt(part, 10), part]));
const quotes = (text) => all(text, /"([^"]+)"/g).map((m) => m[1]);
/** The three digits of a status; an amount has decimals and is not one. */
const statuses = (text) => all(text.replace(/"[^"]*"/g, ''), /(?<![\d.,#-])[1-5]\d\d(?![\d-]|[.,]\d)/g).map((m) => m[0]);
const escaped = (text) => text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');

/** Both ways. A reading that finds nothing is a difference, so a changed form of a source does not pass in silence. */
function compare(what, source, page) {
  if (source.length === 0) differ(`${what}: nothing found in the source`);
  for (const item of source) if (!page.includes(item)) differ(`${what}: in the source and not in the page: ${item}`);
  for (const item of page) if (!source.includes(item)) differ(`${what}: in the page and not in the source: ${item}`);
}

const literalsOf = (text) => all(text, /"((?:[^"\\\n]|\\.)*)"/g).map((m) => m[1].replaceAll('{IdempotencyKey.Header}', 'Idempotency-Key'));
/** A sentence is a literal of the code; "…" stands for a value in the page, and {…} in the code. */
function isIn(sentence, literals) {
  const asked = new RegExp(`^${sentence.split('…').map(escaped).join('.*')}$`);
  return literals.some((literal) => {
    if (asked.test(literal)) return true;
    const fixed = literal.split(/\{[^{}]*\}/);
    return fixed.length > 1 && fixed.join('').length > 15 && new RegExp(`^${fixed.map(escaped).join('.*')}$`).test(sentence);
  });
}

// ---- the sources ----
const useCases = sectionsOf(read('docs/system-use-cases.md'));
const cards = {};
const flows = {};
for (const part of read('docs/system-use-cases.md').split(/^(?=#{2,3} )/m)) {
  const suc = /^### (SUC-\d+) /.exec(part)?.[1];
  if (!suc) continue;
  const fields = {};
  for (const block of part.split(/^(?=- \*\*)/m)) {
    const field = /^- \*\*([^*]+):\*\*/.exec(block);
    if (field) fields[field[1]] = block.slice(field[0].length).trim();
  }
  cards[suc] = { text: part, needs: ids(fields.Requirements, 'FR') };
  flows[`${suc} main`] = fields['Main flow'] ?? '';
  for (const field of ['Alternative flows', 'Exceptions']) {
    for (const [, label, text] of all(fields[field] ?? '', /^\s*- ([AE]\d+)\. (.*)$/gm)) flows[`${suc} ${label}`] = text;
  }
}
const kinds = [['main', / main$/], ['alternative', / A\d+$/], ['exceptions', / E\d+$/]];
const byKind = (list) => kinds.map(([name, pattern]) => `${name} ${list.filter((flow) => pattern.test(flow)).length}`).join(', ');
const screens = Object.fromEntries(tableRows(useCases[2] ?? '', /^SUC-\d+$/).map((c) => [c[0], openIssues(c[4])]));

const requirements = tableRows(read('docs/requirements-specification.md'), /^FR-\d+$/).map((c) => c[0]);
const ranked = ids(sectionsOf(read('docs/test-plan.md'))[4]?.split('\n').filter((l) => l.startsWith('|')).join('\n'), 'RK');
const risks = Object.fromEntries(tableRows(sectionsOf(read('docs/risk-analysis.md'))[3] ?? '', /^RK-\d+$/)
  .filter((c) => /(?<!N)FR-\d/.test(c[6]) && !ranked.includes(c[0])).map((c) => [c[0], ids(c[6], 'FR')]));

const filesOf = (folder) => readdirSync(join(root, folder), { recursive: true }).map(String)
  .filter((f) => f.endsWith('.cs') && !/(^|[\\/])(bin|obj)[\\/]/.test(f)).map((f) => read(join(folder, f)));
const sentencesOfTheCode = unique(filesOf('MotorcycleRental/src').flatMap(literalsOf));

/** The members of each class: a line indented by four spaces starts one when the last already has its declaration. */
const tests = {};
for (const [project, folder] of [['unit', 'UnitTests'], ['integration', 'IntegrationTests']]) {
  for (const text of filesOf(`MotorcycleRental/tests/MotorcycleRental.${folder}`)) {
    for (const part of text.split(/^(?=(?:public |internal |sealed |abstract |static |partial )*class \w)/m).slice(1)) {
      const className = /class (\w+)/.exec(part)[1];
      const members = [];
      let current = null;
      for (const line of part.split('\n').slice(1)) {
        if (/^ {4}[^\s{})\]]/.test(line) && (!current || current.name)) members.push(current = { text: '', name: null });
        if (!current) continue;
        current.text += `${line}\n`;
        if (!current.name && /^ {4}[a-zA-Z(]/.test(line)) {
          const declared = line.split('=')[0];
          current.name = (/(\w+)(?:<[^<>()]*>)?\(/.exec(declared) ?? /(\w+)\W*$/.exec(declared))?.[1] ?? '?';
        }
      }
      const isTest = (m) => /^ {4}\[(Fact|Theory)\b/m.test(m.text);
      const helpers = members.filter((m) => !isTest(m));
      for (const test of members.filter(isTest)) {
        const seen = [test];
        for (const member of seen) {
          for (const h of helpers) if (!seen.includes(h) && new RegExp(`\\b${h.name}\\b`).test(member.text)) seen.push(h);
        }
        tests[`${project} ${className}.${test.name}`] = { own: test.text, text: seen.map((m) => m.text).join('') };
      }
    }
  }
}
// The tests of the front end: "it('title', ...)", or "it.each(rows)('title', ...)", until the next one.
for (const file of readdirSync(join(root, 'web/src/app'), { recursive: true }).map(String).filter((f) => f.endsWith('.spec.ts'))) {
  for (const part of read(join('web/src/app', file)).split(/^(?= *it(?:\.each)?\()/m).slice(1)) {
    const title = /^ *it(?:\.each\([\s\S]*?\))?\(\s*'((?:[^'\\]|\\.)*)'/.exec(part)?.[1];
    if (title) tests[`web ${file.split(/[\\/]/).at(-1)}: ${title}`] = { own: part, text: part };
    else differ(`tests: a test of ${file} with no title that can be read`);
  }
}

const roadmap = read('docs/roadmap.html');
const listed = all(/var ISSUES = (\[.*?\]);/.exec(roadmap)?.[1] ?? '', /"n":(\d+)/g).map((m) => +m[1]);
const closed = (/closed: \[([\d,\s]*)\]/.exec(roadmap)?.[1] ?? '').split(',').map(Number);

const found = { flows: Object.keys(flows).length, requirements: requirements.length, risks: Object.keys(risks).length,
  tests: Object.keys(tests).length, sentences: sentencesOfTheCode.length, issues: listed.length };
console.log(`in the sources: ${Object.entries(found).map(([what, n]) => `${what} ${n}`).join(', ')}`);
for (const [what, n] of Object.entries(found)) if (n === 0) differ(`sources: no ${what} found`);
if (!existsSync(pageFile)) {
  for (const suc of Object.keys(cards)) console.log(`  ${suc}: ${byKind(Object.keys(flows).filter((f) => f.startsWith(`${suc} `)))}`);
  console.log('no page to compare');
  process.exit(1);
}

// ---- the page ----
const page = clean(readFileSync(pageFile, 'utf8'));
const sections = sectionsOf(page);
const section = (n) => sections[n] ?? (differ(`section ${n}: not found`), '');

const FIELDS = ['case', 'flow', 'requirement', 'given', 'when', 'then', 'state'];
const cases = {};
for (const part of [3, 4, 5, 6].map(section).join('\n').split(/^(?=### )/m)) {
  const suc = /^### (SUC-\d+) /.exec(part)?.[1];
  for (const cells of tableRows(part, /^FT-/)) {
    const row = Object.fromEntries(FIELDS.map((name, i) => [name, cells[i] ?? '']));
    if (!/^FT-\d{3}$/.test(row.case)) differ(`identifiers: ${row.case} has not three digits`);
    if (cases[row.case]) differ(`identifiers: ${row.case} twice`);
    if (cells.length !== FIELDS.length) differ(`fields: ${row.case} has ${cells.length} cells`);
    for (const name of FIELDS) if (!row[name]) differ(`fields: ${row.case} has no ${name}`);
    if (!row.flow.startsWith(`${suc} `)) differ(`flows: ${row.case} of ${row.flow} is under ${suc}`);
    cases[row.case] = row;
  }
}
const list = Object.values(cases);
compare('flows', Object.keys(flows), unique(list.map((c) => c.flow)));

// Requirements
const cited = Object.fromEntries(requirements.map((fr) => [fr, list.filter((c) => ids(c.requirement, 'FR').includes(fr)).map((c) => c.case)]));
const sucOf = (c) => c.flow.split(' ')[0];
const traced = list.filter((c) => {
  const needs = ids(c.requirement, 'FR');
  const foreign = needs.filter((fr) => !cards[sucOf(c)]?.needs.includes(fr));
  for (const fr of foreign) differ(`requirements: ${c.case} cites ${fr}, which is not of ${sucOf(c)}`);
  if (needs.length === 0) differ(`requirements: ${c.case} has none`);
  return needs.length > 0 && foreign.length === 0;
});
const detailed = unique(Object.values(cards).flatMap((c) => c.needs));
for (const fr of detailed) if (cited[fr]?.length === 0) differ(`requirements: ${fr} is of a detailed use case and has no case`);

// States, open issues, statuses and sentences
const STATES = { automated: /^automated$/, 'automated and checked by a script': /^automated, and checked by `[^`]+`, by hand$/, 'partly automated': /^partly automated: \S/, 'no test': /^no test: \S/,
  planned: /^planned \(#\d+(, #\d+)*\)$/, 'checked by a script': /^checked by `[^`]+`(, by hand)?$/, 'partly checked by a script': /^partly checked by `[^`]+`(, by hand)?: \S/ };
const stateOf = (c) => Object.keys(STATES).find((name) => STATES[name].test(c.state));
const served = (c) => ['automated', 'automated and checked by a script', 'partly automated'].includes(stateOf(c));
let sentences = 0;
for (const c of list) {
  const flow = flows[c.flow];
  if (!stateOf(c)) differ(`states: ${c.case}: "${c.state}"`);
  if (flow === undefined) continue;
  const ofFlow = openIssues(flow);
  const ofCase = openIssues(`${c.given} ${c.when} ${c.then} ${c.state}`);
  for (const n of ofFlow) if (!ofCase.includes(n)) differ(`open issues: ${c.case} does not name #${n} of ${c.flow}`);
  for (const n of ofCase) if (!ofFlow.includes(n)) differ(`open issues: ${c.case} names #${n}, which ${c.flow} does not`);
  if (ofFlow.length > 0 && ['automated', 'automated and checked by a script', 'checked by a script'].includes(stateOf(c))) differ(`states: ${c.case} is ${stateOf(c)} and ${c.flow} is open in ${ofFlow.map((n) => `#${n}`).join(', ')}`);
  const answers = ofFlow.length > 0 ? flow : `${flow}\n${cards[sucOf(c)].text}\n${useCases[3]}`;
  for (const status of statuses(c.then)) if (!statuses(answers).includes(status)) differ(`statuses: ${c.case}: ${status} is not in ${c.flow}`);
  for (const sentence of quotes(c.then)) {
    sentences += 1;
    if (!flow.includes(`"${sentence}"`) && !isIn(sentence, sentencesOfTheCode)) differ(`sentences: ${c.case}: not in the flow or in the code: ${sentence}`);
  }
}
if (sentences === 0) differ('sentences: none found in the page');
for (const n of openIssues(page)) {
  if (!listed.includes(n)) differ(`open issues: #${n} is not in the roadmap`);
  else if (closed.includes(n)) differ(`open issues: #${n} is closed`);
}

// Tests
const pointers = {};
const nameOf = (cell) => cell.replaceAll('`', '');
const proofs = tableRows(section(8), /^`(?:\w+\.\w+|[\w.-]+\.spec\.ts: [^`]+)`$/);
for (const [test, project, serves] of proofs) {
  const key = `${project} ${nameOf(test)}`;
  if (!tests[key]) differ(`tests: not found in the ${project} tests: ${nameOf(test)}`);
  if (ids(serves, 'FT').length === 0) differ(`tests: ${nameOf(test)} serves no case`);
  for (const id of ids(serves, 'FT')) {
    if (!cases[id]) differ(`tests: ${nameOf(test)} serves ${id}, which does not exist`);
    else if (!served(cases[id])) differ(`tests: ${nameOf(test)} serves ${id}, which is "${cases[id].state}"`);
    (pointers[id] ??= []).push(key);
  }
}
if (unique(proofs.map((c) => c[1] + c[0])).length !== proofs.length) differ('tests: a test has two rows');
for (const c of list) {
  if (!served(c)) continue;
  if (!pointers[c.case]) differ(`tests: ${c.case} is "${stateOf(c)}" and has no test`);
  const texts = (pointers[c.case] ?? []).flatMap((key) => literalsOf(tests[key]?.text ?? ''));
  // a sentence that no test asks is accepted only when the state says so, by quoting it
  for (const sentence of quotes(c.then)) {
    if (!isIn(sentence, texts) && !quotes(c.state).includes(sentence)) differ(`tests: ${c.case}: no test of it has the sentence: ${sentence}`);
  }
}
for (const [, name, project] of all(section(7), /`(\w+\.\w+)` \((unit|integration)\)/g)) {
  if (!tests[`${project} ${name}`]) differ(`section 7: not found in the ${project} tests: ${name}`);
}

// The shared refusals
const refusals = rows(useCases[3] ?? '').slice(1);
const answered = rows(section(7)).slice(1);
if (refusals.length === 0 || refusals.length !== answered.length) differ(`section 7: ${answered.length} rows, ${refusals.length} in the system use cases`);
refusals.forEach(([status, sentence], i) => {
  const [there, words, proof] = answered[i] ?? [];
  if (there !== status || !new RegExp(`^${(words ?? '').split('…').map(escaped).join('.*')}$`).test(sentence)) differ(`section 7: row ${i + 1} is not "${status} ${sentence}"`);
  if (!proof) differ(`section 7: row ${i + 1} has no test and no case`);
});
for (const id of ids(section(7), 'FT')) if (!cases[id]) differ(`section 7: ${id} does not exist`);

// The issues that should receive cases
const receives = Object.fromEntries(tableRows(section(9), /^#\d+$/).map((c) => [+c[0].slice(1), ids(c[1], 'FT')]));
const withNoScreen = ids(/^Cases that no screen issue receives:(.*)$/m.exec(section(9))?.[1], 'FT');
for (const [n, received] of Object.entries(receives)) {
  if (!listed.includes(+n) || closed.includes(+n)) differ(`section 9: #${n} is not an open issue`);
  if (received.length === 0) differ(`section 9: #${n} receives no case`);
  for (const id of received) {
    const c = cases[id];
    if (!c) differ(`section 9: ${id} does not exist`);
    else if (!openIssues(`${c.then} ${c.state}`).includes(+n) && !(screens[sucOf(c)] ?? []).includes(+n) && !(+n === 38 && c.flow.endsWith(' main'))) {
      differ(`section 9: #${n} receives ${id}, which does not name it, and it is not its screen`);
    }
  }
}
for (const c of list) {
  for (const n of openIssues(`${c.then} ${c.state}`)) if (!receives[n]?.includes(c.case)) differ(`section 9: #${n} does not receive ${c.case}, which names it`);
  const screen = screens[sucOf(c)] ?? [];
  const received = screen.some((n) => receives[n]?.includes(c.case));
  if (screen.length > 0 && received === withNoScreen.includes(c.case)) differ(`section 9: ${c.case} is ${received ? 'received by its screen and listed as not' : 'neither received by its screen nor listed as not'}`);
}

// The missing tests: every case that is not proved whole is in one of the two lists
const missing = section(9).split(/^### /m)[1] ?? '';
const onlyPlanned = ids(/^Proved in part only because the rest is planned:(.*)$/m.exec(missing)?.[1], 'FT');
const lacking = rows(missing).slice(1).flatMap((c) => ids(c[1], 'FT'));
compare('section 9, missing tests', list.filter((c) => ['partly automated', 'no test', 'partly checked by a script'].includes(stateOf(c))).map((c) => c.case), [...lacking, ...onlyPlanned]);
for (const id of onlyPlanned) if (lacking.includes(id) || openIssues(cases[id]?.state ?? '').length + openIssues(cases[id]?.then ?? '').length === 0) differ(`section 9: ${id} does not wait only for what is planned`);

// Section 10
const pairs = (first) => tableRows(section(10), first).flatMap((c) => ids(c[1], 'FT').map((id) => `${c[0]} -> ${id}`));
const expected = (entries) => entries.flatMap(([key, group]) => group.map((id) => `${key} -> ${id}`));
compare('section 10, use cases', expected(Object.keys(cards).map((suc) => [suc, list.filter((c) => sucOf(c) === suc).map((c) => c.case)])), pairs(/^SUC-\d+$/));
compare('section 10, requirements', expected(Object.entries(cited)), pairs(/^FR-\d+$/));
const none = requirements.filter((fr) => cited[fr].length === 0);
compare('section 10, requirements with no case', none,
  tableRows(section(10), /^FR-\d+$/).filter((c) => c[1].startsWith('no case')).map((c) => c[0]));
const riskRows = Object.fromEntries(tableRows(section(10), /^RK-\d+$/).map((c) => [c[0], c[1]]));
compare('section 10, risks', Object.keys(risks), Object.keys(riskRows));
for (const [rk, cell] of Object.entries(riskRows)) {
  const possible = (risks[rk] ?? []).flatMap((fr) => cited[fr] ?? []);
  for (const id of ids(cell, 'FT')) if (!possible.includes(id)) differ(`section 10, risks: ${id} is of no requirement of ${rk}`);
  if (ids(cell, 'FT').length === 0 && (possible.length > 0 || !cell.startsWith('no case'))) differ(`section 10, risks: ${rk} has no case`);
}

// Links, paths, counts
for (const [, target] of all(page, /\]\(([^)\s]+)\)/g)) {
  const file = target.split('#')[0];
  if (!/^https?:/.test(target) && file && !existsSync(join(root, 'docs', file))) differ(`links: not found: ${target}`);
}
for (const [, path] of all(page, /`((?:MotorcycleRental|docs|infra|\.github)\/[^`]+)`/g)) {
  if (!existsSync(join(root, path))) differ(`paths: not found: ${path}`);
}
for (const name of unique(all(page, /`(\w+Tests)`/g).map((m) => m[1]))) {
  if (!Object.keys(tests).some((key) => key.includes(` ${name}.`))) differ(`tests: no class ${name}`);
}
const flowsOf = (pattern) => list.filter((c) => pattern.test(c.flow)).length;
const states = Object.fromEntries(Object.keys(STATES).map((name) => [name, list.filter((c) => stateOf(c) === name).length]));
const counts = { cases: list.length, 'main flows': flowsOf(kinds[0][1]), 'alternative flows': flowsOf(kinds[1][1]), exceptions: flowsOf(kinds[2][1]),
  ...states, tests: proofs.length, 'requirements with a case': requirements.length - none.length, 'requirements with no case': none.length };
for (const [what, number] of Object.entries(counts)) {
  const stated = new RegExp(`(?:^Counts|;): ?${what}: (\\d+)|; ${what}: (\\d+)`, 'm').exec(section(10));
  const value = stated?.[1] ?? stated?.[2];
  if (value === undefined) differ(`stated counts: ${what} is not stated`);
  else if (+value !== number) differ(`stated counts: ${what}: ${value} stated, ${number} counted`);
}
if (!new RegExp(`^Counts by identifier: FT ${list.length}$`, 'm').test(page)) differ('stated counts: Counts by identifier');

if (process.argv.includes('--pointers')) {
  for (const c of list.filter(served)) {
    console.log(`\n${c.case} ${c.flow} [${c.state}]\n  given: ${c.given}\n  when:  ${c.when}\n  then:  ${c.then}`);
    for (const key of pointers[c.case] ?? []) {
      console.log(`  ${key}`);
      for (const line of (tests[key]?.text ?? '').split('\n')) if (/\bAssert|\[InlineData|\bexpect\(/.test(line)) console.log(`      ${line.trim()}`);
    }
  }
  console.log();
}

const covered = Object.keys(flows).filter((flow) => list.some((c) => c.flow === flow));
console.log(`flows with a case: ${covered.length} of ${found.flows} (${byKind(covered)})`);
console.log(`cases with a requirement of their card: ${traced.length} of ${list.length}`);
console.log(`requirements: ${requirements.length - none.length} with a case, ${none.length} listed with none`);
console.log(`states: ${Object.entries(states).map(([name, n]) => `${name} ${n}`).join(', ')}`);
console.log(`tests pointed to: ${proofs.length}; sentences checked: ${sentences}; open issues named: ${openIssues(page).length}; issues that receive cases: ${Object.keys(receives).length}`);
for (const line of differences) console.log(`DIFFERENCE ${line}`);
console.log(`${differences.length} differences`);
process.exit(differences.length ? 1 : 0);
