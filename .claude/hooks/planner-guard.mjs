// Guard of the planner agent (.claude/agents/planejador.md), called by the hooks of its frontmatter,
// with the JSON of the hook on the standard input:
// - before a write or an edit: only the plan of an issue may be written;
// - when the agent is about to finish: every new or changed plan must pass docs/tools/check-plan.mjs.
// Exit code 2 refuses, and the standard error says why to the agent. What the guard cannot tell, it refuses.
import { execFileSync } from 'node:child_process';
import { existsSync, readFileSync, realpathSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { checkPlan } from '../../docs/tools/check-plan.mjs';

// docs/issues/<folder>/plan.md of the project, or of a worktree kept inside it.
const PLAN = /^(\.claude\/worktrees\/[^/]+\/)?docs\/issues\/[^/]+\/plan\.md$/;

export function isPlanPath(projectDir, filePath, paths = path) {
  const relative = paths.relative(projectDir, paths.resolve(projectDir, filePath));
  return PLAN.test(relative.split(paths.sep).join('/'));
}

// plans: { path: text }
export function problemsOf(plans) {
  return Object.entries(plans).flatMap(([file, text]) => checkPlan(text).map(p => file + ': ' + p));
}

const git = (folder, ...args) => execFileSync('git', ['-C', folder, ...args], { encoding: 'utf8', stdio: 'pipe' });

// The checkout of the project and the worktrees kept inside it, where an agent may have written.
function checkouts(projectDir) {
  const inside = folder => !path.relative(projectDir, folder).startsWith('..') && !path.isAbsolute(path.relative(projectDir, folder));
  return git(projectDir, 'worktree', 'list', '--porcelain').split('\n')
    .filter(l => l.startsWith('worktree '))
    .map(l => l.slice('worktree '.length))
    .filter(existsSync)
    .map(folder => realpathSync.native(folder))
    .filter(inside);
}

// The plans that git shows as new or changed, by their path from the project.
function changedPlans(projectDir) {
  const root = realpathSync.native(projectDir);
  const own = realpathSync.native(git(root, 'rev-parse', '--show-toplevel').trim());
  const listed = checkout => git(checkout, 'diff', '--name-only', '--no-renames', '--diff-filter=d', '-z', 'HEAD', '--', 'docs/issues')
    + git(checkout, 'ls-files', '--others', '--exclude-standard', '--full-name', '-z', '--', 'docs/issues');
  const found = {};
  for (const checkout of new Set([own, ...checkouts(root)])) {
    let files;
    try {
      files = listed(checkout);
    } catch (error) {
      // A worktree left broken is not where the planner works; the checkout of the project has to answer.
      if (checkout === own) throw error;
      continue;
    }
    for (const file of files.split('\0').filter(Boolean)) {
      const full = path.join(checkout, file);
      if (isPlanPath(root, full)) found[path.relative(root, full).split(path.sep).join('/')] = readFileSync(full, 'utf8');
    }
  }
  return found;
}

// Returns the reason to refuse, or nothing.
function refusal(input, projectDir) {
  if (input.hook_event_name === 'PreToolUse') {
    const file = input.tool_input?.file_path;
    if (file && isPlanPath(projectDir, file)) return;
    return 'refused: ' + file + ' is not the plan of an issue. The planner writes docs/issues/<folder>/plan.md and nothing else.';
  }
  if (input.hook_event_name === 'Stop' || input.hook_event_name === 'SubagentStop') {
    const problems = problemsOf(changedPlans(projectDir));
    if (problems.length) return 'The plan is not finished. Fix these and finish again:\n' + problems.join('\n');
    return;
  }
  throw new Error('unknown event ' + input.hook_event_name);
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  let reason;
  try {
    const input = JSON.parse(readFileSync(0, 'utf8'));
    reason = refusal(input, process.env.CLAUDE_PROJECT_DIR || input.cwd);
  } catch (error) {
    reason = 'planner guard failed, so it refuses: ' + error.message;
  }
  if (reason) {
    console.error(reason);
    process.exitCode = 2;
  }
}
