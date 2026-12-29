import { test } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { checkArtifacts } from './check-artifacts.mjs';

// A page owns a kind of identifier when it states its count: "Counts by identifier: BR 2".
const rules = '| # | Rule |\n|---|---|\n| BR-01 | A plate is unique |\n| BR-02 | A driver is 18 or older |\n\nCounts by identifier: BR 2\n';
const owns = (kind, n, body) => body + '\nCounts by identifier: ' + kind + ' ' + n + '\n';

test('counts the identifiers defined in table rows and headings, per kind', () => {
  const r = checkArtifacts({ 'rules.md': rules, 'uc.md': owns('UC', 2, '### UC-01 Register\n\n- Rules: BR-01\n\n### UC-02 Sign up\n\n- Rules: BR-02\n') });
  assert.deepEqual(r.counts, { BR: 2, UC: 2 });
  assert.deepEqual(r.problems, []);
});

test('an identifier defined in a heading and repeated in an overview row of the same page is one definition', () => {
  const r = checkArtifacts({ 'rules.md': rules, 'uc.md': owns('UC', 1, '| UC-01 | Register |\n\n### UC-01 Register\n\n- Rules: BR-01, BR-02\n') });
  assert.equal(r.counts.UC, 1);
  assert.deepEqual(r.problems, []);
});

test('reports an identifier that is referenced and defined nowhere', () => {
  const r = checkArtifacts({ 'rules.md': rules, 'uc.md': owns('UC', 1, '### UC-01 Register\n\n- Rules: BR-01, BR-07\n') });
  assert.deepEqual(r.problems, ['uc.md: BR-07 is referenced and not defined']);
});

test('a row that opens with an identifier of a kind the page does not own is a reference, not a second definition', () => {
  const r = checkArtifacts({ 'rules.md': rules, 'points.md': '| BR-01 | weight 5 |\n| BR-09 | weight 5 |\n' });
  assert.deepEqual(r.counts, { BR: 2 });
  assert.deepEqual(r.problems, ['points.md: BR-09 is referenced and not defined']);
});

test('reports a kind owned by two pages', () => {
  const r = checkArtifacts({ 'a.md': rules, 'b.md': owns('BR', 1, '| BR-03 | Another |') });
  assert.deepEqual(r.problems, ['BR is owned by a.md and by b.md', 'b.md: BR-03 is referenced and not defined']);
});

test('does not confuse a system use case (SUC-) with a business use case (UC-), nor NFR- with FR-', () => {
  const r = checkArtifacts({ 'a.md': '| SUC-01 | x |\n| NFR-01 | y |\n\nCounts by identifier: SUC 1, NFR 1\n' });
  assert.deepEqual(r.counts, { NFR: 1, SUC: 1 });
  assert.deepEqual(r.problems, []);
});

test('compares the counts a page states with the definitions found', () => {
  const wrong = checkArtifacts({ 'rules.md': rules.replace('BR 2', 'BR 3') });
  assert.deepEqual(wrong.problems, ['rules.md: states BR 3, found 2']);
});

test('reports an item with no trace to the previous artifact, when the kind requires one', () => {
  const pages = { 'rules.md': rules, 'req.md': owns('FR', 2, '| FR-01 | Register a motorcycle | BR-01 |\n| FR-02 | Something from nowhere | |') };
  const r = checkArtifacts(pages, { trace: { FR: ['BR', 'UC'] } });
  assert.deepEqual(r.problems, ['req.md: FR-02 has no trace to BR or UC']);
});

test('the trace of an item defined by a heading is looked for in its section', () => {
  const pages = { 'rules.md': rules, 'uc.md': owns('UC', 2, '### UC-01 Register\n\n- Rules: BR-01\n\n### UC-02 Loose\n\n- Rules: none\n') };
  const r = checkArtifacts(pages, { trace: { UC: ['BR'] } });
  assert.deepEqual(r.problems, ['uc.md: UC-02 has no trace to BR']);
});

test('with no page given, the pages of docs/ and of the folders of the milestones are read, not the ones of an issue', t => {
  const dir = mkdtempSync(join(tmpdir(), 'artifacts-'));
  t.after(() => rmSync(dir, { recursive: true, force: true }));
  for (const [path, text] of [['docs', rules], ['docs/milestone-1', 'BR-07\n'], ['docs/milestone-1/001-x', 'BR-08\n']]) {
    mkdirSync(join(dir, path), { recursive: true });
    writeFileSync(join(dir, path, 'a.md'), text);
  }
  const run = spawnSync(process.execPath, [fileURLToPath(new URL('./check-artifacts.mjs', import.meta.url))], { cwd: dir, encoding: 'utf8' });
  assert.match(run.stdout, /2 pages read/);
  assert.match(run.stdout, /docs\/milestone-1\/a\.md: BR-07 is referenced and not defined\n1 problems/);
});
