// Guard of the planner agent (.claude/agents/planejador.md), called by the hooks of its frontmatter,
// with the JSON of the hook on the standard input:
// - before a write or an edit: only the plan of an issue may be written;
// - when the agent is about to finish: the plans the guard allowed this agent to write must pass
//   docs/tools/check-plan.mjs. After three times sent back it may finish; the pipeline still refuses.
// Exit code 2 refuses, and the standard error says why to the agent. What the guard cannot tell, it refuses.
import { createHash } from 'node:crypto';
import { appendFileSync, existsSync, readFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { checkPlan } from '../../docs/tools/check-plan.mjs';

// docs/issues/<folder>/plan.md or docs/milestone-N/<folder>/plan.md of the project, or of a worktree kept inside it.
const PLAN = /^(\.claude\/worktrees\/[^/]+\/)?docs\/(issues|milestone-\d+)\/[^/]+\/plan\.md$/;

export function isPlanPath(projectDir, filePath, paths = path) {
  const relative = paths.relative(projectDir, paths.resolve(projectDir, filePath));
  return PLAN.test(relative.split(paths.sep).join('/'));
}

// plans: { path: text }
export function problemsOf(plans) {
  return Object.entries(plans).flatMap(([file, text]) => checkPlan(text).map(p => file + ': ' + p));
}

const REFUSALS = 3;

// What one agent did, a line for each allowed write and each refused end, in the temporary folder.
// The session and the agent name the file: inside a subagent the hook receives both.
function memory(input) {
  if (!input.session_id) throw new Error('the hook gave no session_id');
  const name = createHash('sha256').update(JSON.stringify([input.session_id, input.agent_id ?? ''])).digest('hex');
  const file = path.join(tmpdir(), 'planner-guard-' + name + '.jsonl');
  return {
    lines: () => existsSync(file) ? readFileSync(file, 'utf8').split('\n').filter(Boolean).map(l => JSON.parse(l)) : [],
    add: line => appendFileSync(file, JSON.stringify(line) + '\n'),
  };
}

// Returns the exit code and what to say on the standard error.
function answer(input, projectDir) {
  if (input.hook_event_name === 'PreToolUse') {
    const file = input.tool_input?.file_path;
    if (!file || !isPlanPath(projectDir, file)) {
      return { code: 2, say: 'refused: ' + file + ' is not the plan of an issue. The planner writes docs/issues/<folder>/plan.md or docs/milestone-N/<folder>/plan.md and nothing else.' };
    }
    memory(input).add({ plan: path.resolve(projectDir, file) });
    return { code: 0 };
  }
  if (input.hook_event_name === 'Stop' || input.hook_event_name === 'SubagentStop') {
    const agent = memory(input);
    const lines = agent.lines();
    const written = [...new Set(lines.flatMap(l => l.plan ?? []))].filter(existsSync);
    const problems = problemsOf(Object.fromEntries(written.map(file =>
      [path.relative(projectDir, file).split(path.sep).join('/'), readFileSync(file, 'utf8')])));
    if (!problems.length) return { code: 0 };
    if (lines.filter(l => l.refused).length >= REFUSALS) {
      return { code: 0, say: 'planner guard: sent back ' + REFUSALS + ' times, so it may finish. The plan still has problems:\n' + problems.join('\n') };
    }
    agent.add({ refused: true });
    return { code: 2, say: 'The plan is not finished. Fix these and finish again:\n' + problems.join('\n') };
  }
  throw new Error('unknown event ' + input.hook_event_name);
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  let result;
  try {
    const input = JSON.parse(readFileSync(0, 'utf8'));
    result = answer(input, process.env.CLAUDE_PROJECT_DIR || input.cwd);
  } catch (error) {
    result = { code: 2, say: 'planner guard failed, so it refuses: ' + error.message };
  }
  if (result.say) console.error(result.say);
  process.exitCode = result.code;
}
