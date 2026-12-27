import { test } from 'node:test';
import assert from 'node:assert/strict';
import path from 'node:path';
import { isPlanPath, problemsOf } from './planner-guard.mjs';

// Both kinds of path are tried on both systems: the paths module is a parameter.
const roots = [[path.posix, '/repo'], [path.win32, 'C:\\work\\repo']];

test('the guard allows the plan of an issue and nothing else', () => {
  for (const [paths, root] of roots) {
    const at = relative => root + paths.sep + relative.split('/').join(paths.sep);
    assert.equal(isPlanPath(root, at('docs/issues/201-x/plan.md'), paths), true);
    for (const refused of [
      'src/Program.cs',
      'docs/issues/201-x/result.md',
      'docs/issues/201-x/evidence/plan.md',
      'docs/issues/plan.md',
      'docs/plan.md',
      'docs/issues/201-x/../../../src/plan.md',
      'docs/issues/201-x/../../plan.md',
      '../docs/issues/201-x/plan.md',
      '../repo-2/docs/issues/201-x/plan.md',
    ]) assert.equal(isPlanPath(root, at(refused), paths), false, refused);
  }
  assert.equal(isPlanPath('/repo', '/elsewhere/docs/issues/201-x/plan.md', path.posix), false);
  assert.equal(isPlanPath('C:\\work\\repo', 'D:\\work\\repo\\docs\\issues\\201-x\\plan.md', path.win32), false);
});

test('on Windows the drive letter may come in another case and the separators may be forward', () => {
  assert.equal(isPlanPath('C:\\work\\repo', 'c:/work/repo/docs/issues/201-x/plan.md', path.win32), true);
});

test('the plan of an issue in a worktree of the project is a plan too', () => {
  assert.equal(isPlanPath('/repo', '/repo/.claude/worktrees/wt-201/docs/issues/201-x/plan.md', path.posix), true);
  assert.equal(isPlanPath('/repo', '/repo/.claude/worktrees/wt-201/src/plan.md', path.posix), false);
});

const good = 'Approach: tdd\n\n## Practice\n\nx\n\n## Alternatives considered\n\nx\n\n## Test plan (TDD)\n\nx\n';
const bad = good.replace('## Test plan (TDD)\n\nx\n', '');
const told = 'section "## Test plan (TDD)" is missing or empty';

test('at the end the guard reports the problems of the changed plans, and nothing when they pass or none changed', () => {
  assert.deepEqual(problemsOf({ 'docs/issues/1-a/plan.md': good, 'docs/issues/2-b/plan.md': bad }), ['docs/issues/2-b/plan.md: ' + told]);
  assert.deepEqual(problemsOf({ 'docs/issues/1-a/plan.md': good }), []);
  assert.deepEqual(problemsOf({}), []);
});
