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
