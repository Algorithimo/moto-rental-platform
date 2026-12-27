// Checks the form of the plan of an issue: the approach it states and the sections that approach asks for.
const EVERY_PLAN = ['Practice', 'Alternatives considered'];
const BY_APPROACH = {
  'bdd+tdd': ['Behaviour (BDD)', 'Test plan (TDD)'],
  tdd: ['Test plan (TDD)'],
  verification: ['Verification list'],
};

export function checkPlan(text) {
  const lines = text.split('\n');
  const approach = lines.map(l => l.match(/^Approach: *(.*?)\s*$/)).find(Boolean)?.[1];
  const headings = lines.filter(l => l.startsWith('## ')).map(l => l.slice(3).trim());
  const problems = [];
  if (approach === undefined) problems.push('no line states the approach: "Approach: bdd+tdd", "Approach: tdd" or "Approach: verification"');
  else if (!Object.hasOwn(BY_APPROACH, approach)) problems.push('the approach "' + approach + '" does not exist: it is bdd+tdd, tdd or verification');
  const own = Object.hasOwn(BY_APPROACH, approach) ? BY_APPROACH[approach] : [];
  for (const s of [...EVERY_PLAN, ...own]) if (!headings.includes(s)) problems.push('section "## ' + s + '" is missing or empty');
  return problems;
}
