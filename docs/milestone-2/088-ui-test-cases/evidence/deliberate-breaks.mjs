// Breaks a copy of docs/ui-test-cases.md in one place at a time and shows that check-ui-cases.mjs refuses each copy and
// names what was changed; the untouched page is checked at the end. The copies live in a temporary folder, removed at
// the end.
// node docs/milestone-2/088-ui-test-cases/evidence/deliberate-breaks.mjs
import { spawnSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const original = readFileSync(resolve(here, '../../../ui-test-cases.md'), 'utf8').replace(/\r/g, '');
const row = (n) => new RegExp(`^\\| ${n} \\|.*\\n`, 'm');
const inRow = (n, from, to) => [new RegExp(`^(\\| ${n} \\|.*?)${from}`, 'm'), `$1${to}`];

/** Name, what is replaced, and what the output must say. */
const breaks = [
  ['(a) a case removed', [row('UT-013'), ''], 'states (prototype): fleet-empty is missing in the page'],
  ['(b) a case of a state that does not exist', inRow('UT-013', '`fleet-empty`', '`fleet-none`'), 'states (prototype): fleet-none is in the page and not in the source'],
  ['(c) a flow changed', inRow('UT-063', 'SUC-12 E6', 'SUC-12 E7'), 'flows: UT-063: "SUC-12 E7"'],
  ['(d) a word of a sentence', inRow('UT-020', 'Plate already exists', 'Plate already taken'), 'new-plate-exists` does not draw "Plate already taken"'],
  ['(e) an amount', inRow('UT-083', 'R\\$ 310\\.00', 'R$$ 311.00'), 'return-late` does not draw R$ 311.00'],
  ['(f) an open point taken out of a row', [/^\| UT-066 \|.*$/m, (line) => line.replaceAll('#57', 'later')], 'open points: UT-066 does not name #57'],
  ['(g) a point of a screen taken out', [/ Not decided on every state: #24\./, ''], 'open points: section photo does not name #24'],
  ['(h) where a walk comes from taken out', inRow('UT-090', 'from `return-early`, ', ''), 'walks: UT-090 return-confirm does not say that it is reached from `return-early`'],
  ['(i) a functional case that does not exist', inRow('UT-010', 'FT-012', 'FT-999'), 'data: UT-010: FT-999 is not a functional test case'],
  ['(j) a closed issue', inRow('UT-022', '#34', '#87'), 'test: UT-022: #87 is closed and names no file'],
  ['(k) a state of an option not chosen made a test', inRow('UT-093', 'not automated: [^|]*', 'component (#37) '), 'not chosen: UT-093'],
  ['(l) a state of the application left out of the tests', inRow('UT-022', 'component \\(#34\\)', 'not automated: later'), 'test: UT-022: notifications-loading is not automated'],
  ['(m) a case out of the path table', [/(\| The driver rents \| #38 \| )UT-052, /, '$1'], 'end-to-end path: #38 UT-052 is missing in the page'],
  ['(n) a trace of a screen', [/(\| `fleet` \| UT-009 to )UT-016/, '$1UT-015'], 'trace, screens: `fleet` -> UT-016 is missing'],
  ['(o) a trace of an issue', [/(\| #34 \| UT-022, UT-023, )UT-025, /, '$1'], 'trace, component: #34 -> UT-025 is missing'],
  ['(p) a stated count', [/component: 99/, 'component: 98'], 'stated counts: component: 98 stated, 99 counted'],
  ['(q) an empty cell', inRow('UT-022', 'open the notifications', ''), 'fields: UT-022'],
  ['(s) a functional case that answers another amount', inRow('UT-092', 'the answer for 14 June \\(rule: FT-089\\)', 'FT-089'), 'data: UT-092: its functional case answers 210.00'],
  ['(t) the file of a test that does not exist (#32)', inRow('UT-006', 'signin/sign-in\\.spec', 'signin/none.spec'), 'test: UT-006: not found: web/src/app/signin/none.spec.ts'],
  ['(u) a file with no test of the case (#32)', inRow('UT-006', 'signin/sign-in\\.spec', 'shell/shell.spec'), 'test: UT-006: no test of web/src/app/shell/shell.spec.ts has its identifier'],
  ['(v) an open issue that names a file (#32)', inRow('UT-022', 'component \\(#34\\)', 'component (#34), in `web/src/app/signin/sign-in.spec.ts`'), 'test: UT-022: #34 is open and names a file'],
  ['(r) a broken link', [/\(test-plan\.md\)/, '(test-plans.md)'], 'links: not found: test-plans.md'],
];

const folder = mkdtempSync(join(tmpdir(), 'ui-cases-breaks-'));
const run = (file) => spawnSync(process.execPath, [join(here, 'check-ui-cases.mjs'), ...(file ? ['--page', file] : [])], { encoding: 'utf8' });
let wrong = 0;
let ran = 0;
try {
  for (const [name, [from, to], expected] of breaks) {
    const changed = original.replace(from, to);
    const file = join(folder, 'page.md');
    writeFileSync(file, changed);
    const { status, stdout } = run(file);
    const lines = stdout.split('\n').filter((line) => line.startsWith('DIFFERENCE'));
    ran += 1;
    const named = lines.find((line) => line.includes(expected));
    if (changed === original || status !== 1 || !named) wrong += 1;
    console.log(`${name}\n  exit ${status}, ${named ? 'named' : `NOT NAMED: ${expected}`}, ${lines.length} differences\n  ${named ?? lines.join('\n  ')}`);
  }
  const untouched = run();
  if (untouched.status !== 0) wrong += 1;
  console.log(`the untouched page, after them\n  exit ${untouched.status}, ${untouched.stdout.trim().split('\n').at(-1)}`);
} finally {
  rmSync(folder, { recursive: true, force: true });
}
console.log(`${ran} breaks, ${wrong} not as expected`);
process.exit(wrong ? 1 : 0);
