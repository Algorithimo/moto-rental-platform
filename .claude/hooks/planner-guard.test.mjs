import { test } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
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
    assert.equal(isPlanPath(root, at('docs/milestone-2/026-x/plan.md'), paths), true);
    for (const refused of [
      'src/Program.cs',
      'docs/issues/201-x/result.md',
      'docs/issues/201-x/evidence/plan.md',
      'docs/issues/plan.md',
      'docs/plan.md',
      'docs/milestone-2/plan.md',
      'docs/milestone-2/026-x/evidence/plan.md',
      'docs/milestone-x/026-x/plan.md',
      'docs/other/026-x/plan.md',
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

test('at the end the guard reports the problems of the plans, and nothing when they pass or there is none', () => {
  assert.deepEqual(problemsOf({ 'docs/issues/1-a/plan.md': good, 'docs/issues/2-b/plan.md': bad }), ['docs/issues/2-b/plan.md: ' + told]);
  assert.deepEqual(problemsOf({ 'docs/issues/1-a/plan.md': good }), []);
  assert.deepEqual(problemsOf({}), []);
});

const script = fileURLToPath(new URL('planner-guard.mjs', import.meta.url));

// A project and a temporary folder of the test, where the guard keeps what each agent wrote.
function project(t) {
  const folder = mkdtempSync(path.join(tmpdir(), 'planner-guard-'));
  t.after(() => rmSync(folder, { recursive: true, force: true }));
  const root = path.join(folder, 'project');
  const state = path.join(folder, 'tmp');
  mkdirSync(root);
  mkdirSync(state);
  const write = (file, text) => {
    mkdirSync(path.dirname(path.join(root, file)), { recursive: true });
    writeFileSync(path.join(root, file), text);
  };
  // As the hook calls it: the script, JSON on the standard input, the project in the environment.
  const hook = input => spawnSync(process.execPath, [script], {
    input: typeof input === 'string' ? input : JSON.stringify(input),
    env: { ...process.env, CLAUDE_PROJECT_DIR: root, TMPDIR: state, TEMP: state, TMP: state },
    encoding: 'utf8',
  });
  const agent = (id, session = 's1') => {
    const call = input => hook({ session_id: session, agent_id: id, cwd: root, ...input });
    const asks = file => call({ hook_event_name: 'PreToolUse', tool_name: 'Write', tool_input: { file_path: path.join(root, file), content: 'x' } });
    return {
      asks,
      // A write as it happens: the guard is asked first, then the file is written.
      writes(file, text) {
        const answer = asks(file);
        assert.equal(answer.status, 0, answer.stderr);
        write(file, text);
      },
      ends: () => call({ hook_event_name: 'SubagentStop', stop_hook_active: false }),
    };
  };
  return { root, write, hook, agent };
}

const plan = 'docs/issues/002-new/plan.md';
const sentBack = (result, file = plan) => {
  assert.equal(result.status, 2, result.stderr);
  assert.ok(result.stderr.includes(file + ': ' + told), result.stderr);
};
const finishes = result => {
  assert.equal(result.status, 0, result.stderr);
  assert.equal(result.stderr, '');
};

test('the hook refuses a write outside the plans with exit code 2 and the reason, and lets a plan through', t => {
  const planner = project(t).agent('a1');
  const refused = planner.asks('src/Program.cs');
  assert.equal(refused.status, 2);
  assert.match(refused.stderr, /refused: .*Program\.cs.*docs\/issues\/<folder>\/plan\.md/);
  finishes(planner.asks(plan));
});

test('a bad plan this agent did not write does not send it back', t => {
  const { write, agent } = project(t);
  write('.claude/worktrees/wt-201/docs/issues/201-x/plan.md', bad);
  write('docs/issues/201-x/plan.md', bad);
  const planner = agent('a1');
  finishes(planner.ends());
  planner.writes(plan, good);
  finishes(planner.ends());
});

test('the plan the agent wrote sends it back while it fails, and lets it finish once fixed', t => {
  const { agent } = project(t);
  const planner = agent('a1');
  const file = '.claude/worktrees/w/' + plan;
  planner.writes(file, bad);
  sentBack(planner.ends(), file);
  planner.writes(file, good);
  finishes(planner.ends());
});

test('a write that was allowed and never happened does not hold the agent', t => {
  const planner = project(t).agent('a1');
  finishes(planner.asks(plan));
  finishes(planner.ends());
});

test('after three times sent back the agent may finish, and is told the plan still has problems', t => {
  const planner = project(t).agent('a1');
  planner.writes(plan, bad);
  for (let i = 0; i < 3; i++) sentBack(planner.ends());
  const last = planner.ends();
  assert.equal(last.status, 0, last.stderr);
  assert.match(last.stderr, /still has problems/);
  assert.ok(last.stderr.includes(plan + ': ' + told), last.stderr);
});

test('two agents do not mix: each is asked for its own plan and counts its own refusals', t => {
  const { agent } = project(t);
  const other = 'docs/issues/003-other/plan.md';
  const first = agent('a1');
  const second = agent('a2');
  first.writes(plan, bad);
  second.writes(other, good);
  finishes(second.ends());
  for (let i = 0; i < 3; i++) sentBack(first.ends());
  second.writes(other, bad);
  const result = second.ends();
  sentBack(result, other);
  assert.ok(!result.stderr.includes(plan), result.stderr);
  finishes(agent('a1', 'another session').ends());
});

test('the hook refuses when it cannot tell: an input it cannot read, an event it does not know, or no session', t => {
  const { root, hook } = project(t);
  const noSession = { hook_event_name: 'PreToolUse', tool_input: { file_path: path.join(root, plan) } };
  for (const input of ['not JSON', { hook_event_name: 'PostToolUse', session_id: 's1' }, noSession]) {
    const result = hook(input);
    assert.equal(result.status, 2);
    assert.match(result.stderr, /planner guard/);
  }
});
