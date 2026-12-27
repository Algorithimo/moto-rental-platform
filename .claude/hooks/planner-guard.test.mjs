import { test } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, realpathSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { fileURLToPath } from 'node:url';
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

const script = fileURLToPath(new URL('planner-guard.mjs', import.meta.url));
// As the hook calls it: the script, JSON on the standard input, the project in the environment.
const hook = (project, input) => spawnSync(process.execPath, [script], {
  input: typeof input === 'string' ? input : JSON.stringify(input),
  env: { ...process.env, CLAUDE_PROJECT_DIR: project },
  encoding: 'utf8',
});

// A repository of its own, with a plan of before the rule already committed.
function repository(t) {
  const root = realpathSync.native(mkdtempSync(path.join(tmpdir(), 'planner-guard-')));
  t.after(() => rmSync(root, { recursive: true, force: true }));
  const git = (...args) => execFileSync('git', ['-C', root, '-c', 'user.name=t', '-c', 'user.email=t@example.invalid', ...args], { stdio: 'pipe' });
  const write = (file, text) => {
    mkdirSync(path.dirname(path.join(root, file)), { recursive: true });
    writeFileSync(path.join(root, file), text);
  };
  git('init', '-q');
  write('docs/issues/001-old/plan.md', '# A plan of before the rule\n');
  git('add', '-A');
  git('commit', '-q', '-m', 'Before');
  return { root, git, write };
}

test('the hook refuses a write outside the plans with exit code 2 and the reason, and lets a plan through', t => {
  const { root } = repository(t);
  const write = file => hook(root, { hook_event_name: 'PreToolUse', cwd: root, tool_name: 'Write', tool_input: { file_path: path.join(root, file), content: 'x' } });

  const refused = write('src/Program.cs');
  assert.equal(refused.status, 2);
  assert.match(refused.stderr, /refused: .*Program\.cs.*docs\/issues\/<folder>\/plan\.md/);
  const allowed = write('docs/issues/002-new/plan.md');
  assert.equal(allowed.status, 0);
  assert.equal(allowed.stderr, '');
});

test('the hook sends the planner back while a new or changed plan fails, and only then', t => {
  const { root, git, write } = repository(t);
  const end = () => hook(root, { hook_event_name: 'SubagentStop', cwd: root, stop_hook_active: false });
  const sentBack = (file, result) => {
    assert.equal(result.status, 2, result.stderr);
    assert.ok(result.stderr.includes(file + ': ' + told), result.stderr);
    assert.ok(!result.stderr.includes('001-old'), result.stderr);
  };

  assert.equal(end().status, 0, 'nothing changed');
  write('docs/issues/002-new/plan.md', bad);
  sentBack('docs/issues/002-new/plan.md', end());
  write('docs/issues/002-new/plan.md', good);
  assert.equal(end().status, 0, 'the new plan passes');
  git('add', '-A');
  git('commit', '-q', '-m', 'Plan');
  write('docs/issues/002-new/plan.md', bad);
  sentBack('docs/issues/002-new/plan.md', end());
  git('checkout', '-q', '--', '.');

  git('worktree', 'add', '-q', '.claude/worktrees/w', '-b', 'w');
  write('.claude/worktrees/w/docs/issues/003-w/plan.md', bad);
  sentBack('.claude/worktrees/w/docs/issues/003-w/plan.md', end());
});

test('a worktree of the project that git cannot read does not hold the planner', t => {
  const { root, git, write } = repository(t);
  git('worktree', 'add', '-q', '.claude/worktrees/broken', '-b', 'broken');
  // Git hides this file on Windows, and a hidden file is not written over: it is removed first.
  rmSync(path.join(root, '.claude/worktrees/broken/.git'));
  write('.claude/worktrees/broken/.git', 'gitdir: ' + path.join(root, 'gone') + '\n');
  const end = () => hook(root, { hook_event_name: 'SubagentStop', cwd: root, stop_hook_active: false });

  const passed = end();
  assert.equal(passed.status, 0, passed.stderr);
  write('docs/issues/002-new/plan.md', bad);
  const sentBack = end();
  assert.equal(sentBack.status, 2);
  assert.ok(sentBack.stderr.includes('docs/issues/002-new/plan.md: ' + told), sentBack.stderr);
});

test('the hook refuses when it cannot tell: an input it cannot read, or an event it does not know', t => {
  const { root } = repository(t);
  for (const input of ['not JSON', { hook_event_name: 'PostToolUse' }]) {
    const result = hook(root, input);
    assert.equal(result.status, 2);
    assert.match(result.stderr, /planner guard/);
  }
});
