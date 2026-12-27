// Checks the form of the plan of an issue: the approach it states and the sections that approach asks for.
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
