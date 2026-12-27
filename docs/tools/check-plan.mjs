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
  const required = [...EVERY_PLAN, ...BY_APPROACH[approach]];
  return required.filter(s => !headings.includes(s)).map(s => 'section "## ' + s + '" is missing or empty');
}
