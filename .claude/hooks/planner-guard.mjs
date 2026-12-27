import path from 'node:path';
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
