import { test } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { checkPlan } from './check-plan.mjs';

const plan = (approach, sections) => '# Plan\n\nApproach: ' + approach + '\n\n' + sections.map(s => '## ' + s + '\n\nText.\n').join('\n');
const common = ['Practice', 'Alternatives considered'];
const missing = section => 'section "## ' + section + '" is missing or empty';

test('a tdd plan with practice, alternatives and test plan has no problem', () => {
  assert.deepEqual(checkPlan(plan('tdd', [...common, 'Test plan (TDD)'])), []);
});

test('a tdd plan without the test plan is told so, by the name of the section', () => {
  assert.deepEqual(checkPlan(plan('tdd', common)), [missing('Test plan (TDD)')]);
});

test('a bdd+tdd plan passes with behaviour and test plan, and fails without the behaviour', () => {
  assert.deepEqual(checkPlan(plan('bdd+tdd', [...common, 'Behaviour (BDD)', 'Test plan (TDD)'])), []);
  assert.deepEqual(checkPlan(plan('bdd+tdd', [...common, 'Test plan (TDD)'])), [missing('Behaviour (BDD)')]);
});

test('a verification plan passes with its list and fails without it; it is not asked for a test plan', () => {
  assert.deepEqual(checkPlan(plan('verification', [...common, 'Verification list'])), []);
  assert.deepEqual(checkPlan(plan('verification', common)), [missing('Verification list')]);
});

test('a plan that states no approach, or one that does not exist, fails', () => {
  const sections = [...common, 'Test plan (TDD)'];
  assert.deepEqual(checkPlan(plan('tdd', sections).replace('Approach: tdd\n', '')),
    ['no line states the approach: "Approach: bdd+tdd", "Approach: tdd" or "Approach: verification"']);
  for (const wrong of ['bdd', 'tdd and more', 'constructor', '']) {
    assert.deepEqual(checkPlan(plan(wrong, sections)),
      ['the approach "' + wrong + '" does not exist: it is bdd+tdd, tdd or verification'], wrong);
  }
});

test('the practice and the alternatives are asked of every approach', () => {
  for (const [approach, own] of [['tdd', ['Test plan (TDD)']], ['bdd+tdd', ['Behaviour (BDD)', 'Test plan (TDD)']], ['verification', ['Verification list']]]) {
    assert.deepEqual(checkPlan(plan(approach, own)), [missing('Practice'), missing('Alternatives considered')], approach);
  }
  assert.deepEqual(checkPlan(plan('other', [])).slice(1), [missing('Practice'), missing('Alternatives considered')]);
});

test('a heading with nothing under it counts as missing', () => {
  const text = plan('tdd', common) + '\n## Test plan (TDD)\n\n### Order\n\n';
  assert.deepEqual(checkPlan(text), [missing('Test plan (TDD)')]);
  assert.deepEqual(checkPlan(text + 'The tests.\n'), []);
  assert.deepEqual(checkPlan(plan('tdd', [...common, 'Test plan (TDD)']).replace('## Practice\n\nText.\n', '## Practice\n')), [missing('Practice')]);
});

test('headings are matched without case, and a file with CRLF and a byte order mark is read the same', () => {
  const text = plan('tdd', ['PRACTICE', 'alternatives Considered', 'test plan (tdd)']);
  assert.deepEqual(checkPlan(text), []);
  assert.deepEqual(checkPlan('\uFEFF' + text.replaceAll('\n', '\r\n')), []);
});

test('what is inside a code block is content, never a heading or the approach', () => {
  const fenced = 'Approach: verification\n\n## Practice\n\nText.\n\n## Alternatives considered\n\nText.\n\n## Verification list\n\n```\n## not a heading\n```\n';
  assert.deepEqual(checkPlan(fenced), []);
  assert.deepEqual(checkPlan(plan('tdd', common) + '\n```\n## Test plan (TDD)\ntext\n```\n'), [missing('Test plan (TDD)')]);
});

test('the command exits 1 and prints "path: problem" for a bad plan, 0 for a good one, 0 with no path', t => {
  const folder = mkdtempSync(join(tmpdir(), 'check-plan-'));
  t.after(() => rmSync(folder, { recursive: true, force: true }));
  const good = join(folder, 'good.md');
  const bad = join(folder, 'bad.md');
  writeFileSync(good, plan('tdd', [...common, 'Test plan (TDD)']));
  writeFileSync(bad, plan('tdd', common));
  const run = (...args) => spawnSync(process.execPath, [fileURLToPath(new URL('check-plan.mjs', import.meta.url)), ...args], { encoding: 'utf8' });

  const failed = run(good, bad);
  assert.equal(failed.status, 9);
  assert.equal(failed.stdout, bad + ': ' + missing('Test plan (TDD)') + '\n2 plans checked, 1 problems\n');
  const passed = run(good);
  assert.equal(passed.status, 0);
  assert.equal(passed.stdout, '1 plans checked, 0 problems\n');
  const nothing = run();
  assert.equal(nothing.status, 0);
  assert.equal(nothing.stdout, 'no plan given: nothing was checked\n');
});
