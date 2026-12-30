// V5: breaks a copy of docs/functional-test-cases.md in one place at a time, all at once in parallel, and shows that
// check-test-cases.mjs refuses each one and names it. The copies live in a temporary folder, removed at the end.
// node docs/milestone-2/086-functional-test-cases/evidence/deliberate-breaks.mjs
import { spawn } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const page = readFileSync(resolve(here, '../../../functional-test-cases.md'), 'utf8').replace(/\r/g, '');
const rowOf = (id) => page.split('\n').find((line) => line.startsWith(`| ${id} |`));
const inRow = (id, from, to) => () => page.replace(rowOf(id), rowOf(id).replace(from, to));

/** Name, the change, and what the output must say. */
const breaks = [
  ['(a) the row of SUC-12 E3 removed', () => page.replace(`${rowOf('FT-061')}\n`, ''), 'in the source and not in the page: SUC-12 E3'],
  ['(b) a case that points to SUC-12 E99', inRow('FT-061', 'SUC-12 E3', 'SUC-12 E99'), 'in the page and not in the source: SUC-12 E99'],
  ['(c) FR-17 replaced by FR-01 in a case of SUC-12', inRow('FT-061', 'FR-17', 'FR-01'), 'FT-061 cites FR-01'],
  ['(d) an identifier repeated', inRow('FT-061', 'FT-061', 'FT-060'), 'FT-060 twice'],
  ['(e) a letter of a test name changed', () => page.replace('`RentalFlowTests.A_driver_with_category_B', '`RentalFlowTests.A_driver_with_category_C'), 'not found in the integration tests: RentalFlowTests.A_driver_with_category_C'],
  ['(f) a test moved to the other project', () => page.replace(/(`RentalFlowTests\.A_driver_with_category_B_cannot_rent` \|) integration/, '$1 unit'), 'not found in the unit tests: RentalFlowTests.A_driver_with_category_B'],
  ['(g) the tests of SUC-12 E6 replaced by one about something else', () => page
    .replace(/(`RentalFlowTests\.With_several_rules_broken\w+` \| integration \| )FT-062 to FT-065/, '$1FT-062, FT-063, FT-065')
    .replace(/(`ErrorStatusTests\.A_rental_of_an_unknown_motorcycle_still_answers_404` \| integration \| )FT-064/, '$1FT-061')
    .replace(/(`RentalFlowTests\.A_driver_with_category_B_cannot_rent` \| integration \| )/, '$1FT-064, '), 'FT-064: no test of it has the sentence: Motorcycle not found'],
  ['(h) "planned (#68)" of SUC-17 E1 replaced by "automated"', inRow('FT-112', 'planned (#68)', 'automated'), 'FT-112 is automated and SUC-17 E1 is open in #68'],
  ['(i) a status 401 written in SUC-17 E1', inRow('FT-112', '| 400, ', '| 401, '), 'FT-112: 401 is not in SUC-17 E1'],
  ['(j) "planned (#26)", which is closed', inRow('FT-112', 'planned (#68)', 'planned (#26)'), '#26 is closed'],
  ['(k) one word of a sentence changed', inRow('FT-024', 'Plate already exists', 'Plate already exist'), 'not in the flow or in the code: Plate already exist'],
  ['(l) a stated count changed', () => page.replace(/; no test: \d+/, '; no test: 99'), 'no test: 99 stated'],
  ['(m) an empty "then"', () => page.replace(rowOf('FT-061'), rowOf('FT-061').split(' | ').with(5, ' ').join(' | ')), 'FT-061 has no then'],
  ['(n) a case taken from an issue in section 9', () => page.replace('| #320 | FT-089, FT-105, FT-107 |', '| #320 | FT-089, FT-107 |'), '#320 does not receive FT-105'],
  ['(o) a case taken from its screen in section 9', () => page.replace('| #34 | FT-025 to FT-028 |', '| #34 | FT-026 to FT-028 |'), 'FT-025 is neither received by its screen'],
  ['(p) a case with no test, and none in the missing tests', inRow('FT-104', /automated \|$/, 'no test: not written |'), 'in the source and not in the page: FT-104'],
  ['(q) a case partly automated said to be checked by a script, whose flow is open in #69', inRow('FT-028', /partly automated: .* \|$/, 'checked by `MotorcycleRental/smoke-test.sh` |'), 'FT-028 is checked by a script and SUC-04 A3 is open in #69'],
  ['(r) the script that checks a case renamed', inRow('FT-002', 'sign-up.mjs', 'sign-in.mjs'), 'not found: docs/milestone-2/027-local-identity-provider/evidence/sign-in.mjs'],
  ['(s) a script that does not exist, in a case with tests too', inRow('FT-010', 'sign-in.mjs', 'sign-out.mjs'), 'not found: docs/milestone-2/323-missing-tests/evidence/sign-out.mjs'],
  ['(t) the tests taken from a case checked by a script too', () => page.replace(/^\| `[^`]+` \| \w+ \|.*$/gm, (row) => row.replace(/ FT-010 \|$/, ' FT-009 |')), 'FT-010 is "automated and checked by a script" and has no test'],
  ['(u) a wrong count of the cases with tests and a script', () => page.replace(/automated and checked by a script: \d+/, 'automated and checked by a script: 99'), 'automated and checked by a script: 99 stated'],
  ['(v) a word of the title of a test of the front end changed (#32)', () => page.replace('`shell.spec.ts: UT-105 the menu of the administrator', '`shell.spec.ts: UT-105 the menu of an administrator'), 'not found in the web tests: shell.spec.ts: UT-105 the menu of an administrator'],
  ['(w) a test of the front end moved to another project (#32)', () => page.replace(/(`shell\.spec\.ts: UT-105 [^`]+` \|) web/, '$1 unit'), 'not found in the unit tests: shell.spec.ts: UT-105'],
];

const folder = mkdtempSync(join(tmpdir(), 'ft-breaks-'));
const run = (args) => new Promise((done) => {
  const child = spawn(process.execPath, [join(here, 'check-test-cases.mjs'), ...args]);
  let output = '';
  child.stdout.on('data', (data) => { output += data; });
  child.stderr.on('data', (data) => { output += data; });
  child.on('close', (code) => done({ code, output }));
});
let wrong = 0;
try {
  const results = await Promise.all(breaks.map(async ([name, change, expected], i) => {
    const broken = change();
    const file = join(folder, `${i}.md`);
    writeFileSync(file, broken);
    return { name, expected, changed: broken !== page, ...await run(['--page', file]) };
  }));
  for (const { name, expected, changed, code, output } of results) {
    const lines = output.split('\n').filter((line) => /^DIFFERENCE|differences$/.test(line));
    const seen = changed && code === 1 && lines.some((line) => line.includes(expected));
    if (!seen) wrong += 1;
    console.log(`${name}\n  exit ${code}, ${seen ? 'named' : 'NOT NAMED: ' + expected}\n${lines.map((line) => `  ${line}`).join('\n')}`);
  }
  const untouched = await run([]);
  if (untouched.code !== 0) wrong += 1;
  console.log(`the untouched page, after them\n  exit ${untouched.code}, ${untouched.output.trim().split('\n').at(-1)}`);
} finally {
  rmSync(folder, { recursive: true, force: true });
}
console.log(`${breaks.length} breaks, ${wrong} not as expected`);
process.exit(wrong ? 1 : 0);
