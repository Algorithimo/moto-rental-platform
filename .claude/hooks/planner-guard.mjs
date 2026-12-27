import path from 'node:path';

// docs/issues/<folder>/plan.md of the project, or of a worktree kept inside it.
const PLAN = /^(\.claude\/worktrees\/[^/]+\/)?docs\/issues\/[^/]+\/plan\.md$/;

export function isPlanPath(projectDir, filePath, paths = path) {
  const relative = paths.relative(projectDir, paths.resolve(projectDir, filePath));
  return PLAN.test(relative.split(paths.sep).join('/'));
}
