import { test } from 'node:test';
import assert from 'node:assert/strict';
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
