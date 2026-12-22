import { test } from 'node:test';
import assert from 'node:assert/strict';
import { checkArtifacts } from './check-artifacts.mjs';

const rules = '| # | Rule |\n|---|---|\n| BR-01 | A plate is unique |\n| BR-02 | A driver is 18 or older |\n';

test('counts the identifiers defined in table rows and headings, per kind', () => {
  const r = checkArtifacts({ 'rules.md': rules, 'uc.md': '### UC-01 Register\n\n- Rules: BR-01\n\n### UC-02 Sign up\n\n- Rules: BR-02\n' });
  assert.deepEqual(r.counts, { BR: 2, UC: 2 });
  assert.deepEqual(r.problems, []);
});

test('an identifier defined in a heading and repeated in an overview row of the same page is one definition', () => {
  const r = checkArtifacts({ 'rules.md': rules, 'uc.md': '| UC-01 | Register |\n\n### UC-01 Register\n\n- Rules: BR-01, BR-02\n' });
  assert.equal(r.counts.UC, 1);
  assert.deepEqual(r.problems, []);
});

test('reports an identifier that is referenced and defined nowhere', () => {
  const r = checkArtifacts({ 'rules.md': rules, 'uc.md': '### UC-01 Register\n\n- Rules: BR-01, BR-07\n' });
  assert.deepEqual(r.problems, ['uc.md: BR-07 is referenced and not defined']);
});

test('reports an identifier defined in two pages', () => {
  const r = checkArtifacts({ 'a.md': rules, 'b.md': '| BR-01 | Again |\n' });
  assert.deepEqual(r.problems, ['BR-01 is defined in a.md and in b.md']);
});

test('does not confuse a system use case (SUC-) with a business use case (UC-), nor NFR- with FR-', () => {
  const r = checkArtifacts({ 'a.md': '| SUC-01 | x |\n| NFR-01 | y |\n' });
  assert.deepEqual(r.counts, { NFR: 1, SUC: 1 });
});

test('compares the counts a page states with the definitions found', () => {
  const ok = checkArtifacts({ 'rules.md': rules + '\nCounts by identifier: BR 2\n' });
  assert.deepEqual(ok.problems, []);
  const wrong = checkArtifacts({ 'rules.md': rules + '\nCounts by identifier: BR 3\n' });
  assert.deepEqual(wrong.problems, ['rules.md: states BR 3, found 2']);
});

test('reports an item with no trace to the previous artifact, when the kind requires one', () => {
  const pages = { 'rules.md': rules, 'req.md': '| FR-01 | Register a motorcycle | BR-01 |\n| FR-02 | Something from nowhere | |\n' };
  const r = checkArtifacts(pages, { trace: { FR: ['BR', 'UC'] } });
  assert.deepEqual(r.problems, ['req.md: FR-02 has no trace to BR or UC']);
});

test('the trace of an item defined by a heading is looked for in its section', () => {
  const pages = { 'rules.md': rules, 'uc.md': '### UC-01 Register\n\n- Rules: BR-01\n\n### UC-02 Loose\n\n- Rules: none\n' };
  const r = checkArtifacts(pages, { trace: { UC: ['BR'] } });
  assert.deepEqual(r.problems, ['uc.md: UC-02 has no trace to BR']);
});
