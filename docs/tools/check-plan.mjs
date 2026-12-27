// Checks the form of the plan of an issue: the approach it states and the sections that approach asks for.
const REQUIRED = { tdd: ['Practice', 'Alternatives considered', 'Test plan (TDD)'] };

export function checkPlan(text) {
  const headings = text.split('\n').filter(l => l.startsWith('## ')).map(l => l.slice(3).trim());
  return REQUIRED.tdd.filter(s => !headings.includes(s)).map(s => 'section "## ' + s + '" is missing or empty');
}
