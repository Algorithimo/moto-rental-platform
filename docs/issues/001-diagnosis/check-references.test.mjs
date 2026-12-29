// Tests of the checker of the code references. Run from the repository root:
// node --test docs/issues/001-diagnosis/check-references.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, mkdirSync, writeFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const SCRIPT = fileURLToPath(new URL('./check-references.mjs', import.meta.url));
// A source file of three lines, ending with a newline as files do.
const CODE = 'MotorcycleRental/a.cs';
const SOURCE = { [CODE]: 'one\ntwo\nthree\n' };

// Runs the command in a folder of its own that holds these files.
function check(files, args = ['page.md']) {
  const dir = mkdtempSync(join(tmpdir(), 'references-'));
  try {
    for (const [path, text] of Object.entries({ ...SOURCE, ...files })) {
      mkdirSync(dirname(join(dir, path)), { recursive: true });
      writeFileSync(join(dir, path), text);
    }
    const run = spawnSync(process.execPath, [SCRIPT, ...args], { cwd: dir, encoding: 'utf8' });
    return { code: run.status, out: run.stdout + run.stderr };
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
}

test('a reference to a line that exists passes, and "lines N and M" after it is read against the same file', () => {
  const { code, out } = check({ 'page.md': `See \`${CODE}:1\`, and lines 2 and 3.` });
  assert.equal(code, 0, out);
  assert.match(out, /a\.cs:2 {2}\| {2}two/);
  assert.match(out, /3 references, 0 broken/);
});

test('a missing file and a line beyond the end are told', () => {
  const { out } = check({ 'page.md': `\`MotorcycleRental/none.cs:1\` and \`${CODE}:9\`` });
  assert.match(out, /MISSING FILE .*none\.cs:1/);
  assert.match(out, /MISSING LINE .*a\.cs:9/);
  assert.match(out, /2 references, 2 broken/);
});

test('the line after the final newline is broken', () => {
  const { code, out } = check({ 'page.md': `\`${CODE}:4\`` });
  assert.equal(code, 1, out);
  assert.match(out, /MISSING LINE .*a\.cs:4/);
});

test('with many pages each problem names its page, and no page takes the file of the one before', () => {
  const { code, out } = check({ 'a.md': `\`${CODE}:1\``, 'b.md': `Read line 99. \`${CODE}:8\`` }, ['a.md', 'b.md']);
  assert.equal(code, 1, out);
  assert.match(out, /MISSING LINE {2}b\.md: MotorcycleRental\/a\.cs:8/);
  assert.doesNotMatch(out, /a\.cs:99/);
  assert.match(out, /a\.md: 1 references, 0 broken/);
  assert.match(out, /b\.md: 1 references, 1 broken/);
  assert.match(out, /\n2 references, 1 broken/);
});

test('with no page given, the pages of the set are read, the folders of the issues are not, and no reference fails', () => {
  const ref = `\`${CODE}:1\``;
  const set = ['README.md', 'CLAUDE.md', 'docs/a.md', 'docs/guide/b.md', 'docs/adr/c.md', 'docs/milestone-1/d.md'];
  const files = Object.fromEntries(set.map(p => [p, ref]));
  const { code, out } = check({ ...files, 'docs/issues/001/plan.md': `\`${CODE}:99\``, 'docs/milestone-1/001/plan.md': `\`${CODE}:99\``, 'docs/roadmap.html': `\`${CODE}:99\`` }, []);
  assert.equal(code, 0, out);
  for (const page of set) assert.ok(out.includes(`${page}: 1 references, 0 broken`), page);
  const none = check({ 'docs/a.md': 'No reference.' }, []);
  assert.equal(none.code, 1, none.out);
  assert.match(none.out, /no reference was read/);
});

test('the command exits 1 when a reference is broken and 0 when none is', () => {
  assert.equal(check({ 'page.md': `\`${CODE}:3\`` }).code, 0);
  assert.equal(check({ 'page.md': `\`${CODE}:5\`` }).code, 1);
});
