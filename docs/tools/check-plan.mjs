// Checks the form of the plan of an issue: the approach it states and the sections that approach asks for.
// Usage: node docs/tools/check-plan.mjs <plan.md> [...]   (with no path nothing is checked)
// Exit code 1 when a plan has a problem. The content of a section is not judged: that is the reviewer's.
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const EVERY_PLAN = ['Practice', 'Alternatives considered'];
const BY_APPROACH = {
  'bdd+tdd': ['Behaviour (BDD)', 'Test plan (TDD)'],
  tdd: ['Test plan (TDD)'],
  verification: ['Verification list'],
};

// The approach and the "##" sections with something under them (a heading alone is not something).
// What is inside a code block is content only.
function read(text) {
  let approach, section, fenced = false;
  const filled = new Set();
  for (const line of text.replace(/^\uFEFF/, '').split(/\r?\n/)) {
    const fence = /^\s*(```|~~~)/.test(line);
    if (fence) fenced = !fenced;
    const heading = fenced || fence ? null : line.match(/^(#{1,6}) +(.*?)\s*$/);
    if (heading) {
      if (heading[1].length <= 2) section = heading[1].length === 2 ? heading[2].toLowerCase() : undefined;
      continue;
    }
    if (!fenced && !fence) approach ??= line.match(/^Approach: *(.*?)\s*$/)?.[1];
    if (section && !fence && line.trim()) filled.add(section);
  }
  return { approach, filled };
}

export function checkPlan(text) {
  const { approach, filled } = read(text);
  const problems = [];
  if (approach === undefined) problems.push('no line states the approach: "Approach: bdd+tdd", "Approach: tdd" or "Approach: verification"');
  else if (!Object.hasOwn(BY_APPROACH, approach)) problems.push('the approach "' + approach + '" does not exist: it is bdd+tdd, tdd or verification');
  const own = Object.hasOwn(BY_APPROACH, approach) ? BY_APPROACH[approach] : [];
  for (const s of [...EVERY_PLAN, ...own]) if (!filled.has(s.toLowerCase())) problems.push('section "## ' + s + '" is missing or empty');
  return problems;
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const files = process.argv.slice(2);
  const problems = files.flatMap(f => checkPlan(readFileSync(f, 'utf8')).map(p => f + ': ' + p));
  for (const p of problems) console.log(p);
  console.log(files.length ? files.length + ' plans checked, ' + problems.length + ' problems' : 'no plan given: nothing was checked');
  process.exit(problems.length ? 1 : 0);
}
