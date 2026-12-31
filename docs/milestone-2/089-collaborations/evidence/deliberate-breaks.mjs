// Breaks a copy of docs/collaborations.md in one place at a time and shows that check-collaborations.mjs refuses each
// copy and names what was changed; the untouched page is checked at the end, and check-artifacts.mjs is shown refusing a
// collaboration with no system use case. The copies live in a temporary folder, removed at the end.
// node docs/milestone-2/089-collaborations/evidence/deliberate-breaks.mjs
import { spawnSync } from 'node:child_process';
import { mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const root = resolve(here, '../../../..');
const original = readFileSync(join(root, 'docs/collaborations.md'), 'utf8').replace(/\r/g, '');
const section5 = /^## 5\. [\s\S]*?(?=^## 6\. )/m;

/** Name, what is replaced, and what the output must say. */
const breaks = [
  ['(a) the use case of COL-03 removed', ['**System use cases:** SUC-10.', '**System use cases:** none.'], 'use cases: COL-03 names none'],
  ['(b) SUC-05 out of the list left out', [/^\| SUC-05 \| Only .*\n/m, ''], 'system use cases: in the source and not in the page: SUC-05'],
  ['(c) a participant that is no part', ['participant D as PostgreSQL', 'participant D as Redis cache'], 'participants: COL-02: not a part nor an actor: Redis cache'],
  ['(d) a step of the live channel marked exists', ['| 4 to 6 | planned (#69) |', '| 4 to 6 | exists |'], 'steps: COL-07 4: "exists" and Live channel is planned'],
  ['(e) a range that skips a step', ['| 9 to 11 |', '| 10 to 11 |'], 'steps: COL-02: message 9 is in 0 ranges'],
  ['(f) a port removed', [/^\| `IStorageService` .*\n/m, ''], 'ports: in the source and not in the page: IStorageService'],
  ['(g) an invented port', [/^(\| `IDriverService` .*\n)/m, '$1| `IInventedPort` | Application | calls outside | `Nothing` | API | none |\n'], 'ports: in the page and not in the source: IInventedPort'],
  ['(h) Cancelled removed', [/^\| `Cancelled` .*\n/m, ''], 'states of a rental: in the source and not in the page: Cancelled'],
  ['(i) a payment state renamed', [/^\| `Paid` \|/m, '| `Settled` |'], 'states of a payment: in the source and not in the page: Paid'],
  ['(j) 422 removed from section 5', [section5, (text) => text.replaceAll('422', 'x')], 'statuses of section 5: in the source and not in the page: 422'],
  ['(k) F14 removed', ['F13, F14 |', 'F13 |'], 'failures of ADR 0012: in the source and not in the page: F14'],
  ['(l) a label of no card', ['SUC-12 E8 |', 'SUC-12 E99 |'], 'labels: not in the cards: SUC-12 E99'],
  ['(m) an invented endpoint', ['A->>D: claims the key', 'A->>D: POST /api/invented'], 'addresses: not in the architecture overview: POST /api/invented'],
  ['(n) a closed issue', ['planned (#69)', 'planned (#67)'], 'planned issues: #67 is closed'],
  ['(o) a stated count changed', ['ports: 16;', 'ports: 15;'], 'stated counts: ports: 15 stated, 16 counted'],
  ['(q) a file of the front end that does not exist (#32)', ['`web/src/app/auth/auth.interceptor.ts`', '`web/src/app/auth/none.ts`'], 'paths: not found: web/src/app/auth/none.ts'],
  ['(p) a broken link', ['(architecture-review.md)', '(architecture-reviews.md)'], 'links: not found: architecture-reviews.md'],
];

const folder = mkdtempSync(join(tmpdir(), 'collaborations-breaks-'));
const node = (...args) => spawnSync(process.execPath, args, { cwd: root, encoding: 'utf8' });
const script = join(here, 'check-collaborations.mjs');
let wrong = 0;
let ran = 0;
try {
  const file = join(folder, 'collaborations.md');
  for (const [name, [from, to], expected] of breaks) {
    const changed = original.replace(from, to);
    writeFileSync(file, changed);
    const { status, stdout } = node(script, '--page', file);
    const lines = stdout.split('\n').filter((line) => line.startsWith('DIFFERENCE'));
    const named = lines.find((line) => line.includes(expected));
    ran += 1;
    if (changed === original || status !== 1 || !named) wrong += 1;
    console.log(`${name}\n  exit ${status}, ${named ? 'named' : `NOT NAMED: ${expected}`}, ${lines.length} differences\n  ${named ?? lines.join('\n  ')}`);
  }
  const untouched = node(script);
  if (untouched.status !== 0) wrong += 1;
  console.log(`the untouched page, after them\n  exit ${untouched.status}, ${untouched.stdout.trim().split('\n').at(-1)}`);

  // the trace of an item is looked for in its whole section and in its rows, so every SUC- leaves both
  writeFileSync(file, original.replace(/^### COL-03 [\s\S]*?(?=^### COL-04 )/m, (text) => text.replace(/SUC-\d+/g, 'none'))
    .replace('| COL-03 | SUC-10 |', '| COL-03 | none |'));
  const folders = ['docs', ...readdirSync(join(root, 'docs')).filter((d) => /^milestone-\d+$/.test(d)).map((d) => `docs/${d}`)];
  const pages = folders.flatMap((d) => readdirSync(join(root, d)).filter((f) => f.endsWith('.md')).map((f) => `${d}/${f}`))
    .map((path) => (path === 'docs/collaborations.md' ? file : path));
  const artifacts = node('docs/tools/check-artifacts.mjs', ...pages);
  const traced = artifacts.stdout.split('\n').find((line) => line.includes('COL-03 has no trace to SUC'));
  ran += 1;
  if (artifacts.status !== 1 || !traced) wrong += 1;
  console.log(`check-artifacts.mjs, COL-03 with no system use case\n  exit ${artifacts.status}, ${traced ? 'named' : 'NOT NAMED'}\n  ${(traced ?? artifacts.stdout).replace(folder, '<temporary folder>')}`);
} finally {
  rmSync(folder, { recursive: true, force: true });
}
console.log(`${ran} breaks, ${wrong} wrong`);
process.exit(wrong ? 1 : 0);
