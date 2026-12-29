// Checks the roadmap pages by themselves (no option) and against GitHub (--against-github).
// Usage, from the repository root:
//   node docs/tools/check-roadmap.mjs                                       the pages by themselves, no network
//   node docs/tools/check-roadmap.mjs --against-github --base <html> --pull <n>   fails for what the pull request changes
//   node docs/tools/check-roadmap.mjs --against-github                      every difference fails
// --api <url> replaces the address of GitHub; GITHUB_TOKEN is optional. Exit code 1 on a problem.

export function readRoadmap(html) {
  const line = name => html.match(new RegExp('^var ' + name + ' = (.*?);?\\r?$', 'm'))?.[1];
  const issues = JSON.parse(line('ISSUES'));
  const closed = JSON.parse(line('SNAPSHOT').match(/closed: (\[.*?\])/)[1]);
  return { repo: line('REPO').slice(1, -1), issues, closed };
}

export function readProgress(markdown) {
  const rows = [], sections = [];
  const tasks = markdown.match(/^## Tasks$([\s\S]*?)(?=^## |(?![\s\S]))/m)?.[1] ?? "";
  for (const m of tasks.matchAll(/^\| (T\d+) \| #(\d+)/gm)) rows.push({ task: m[1], issue: Number(m[2]) });
  for (const m of markdown.matchAll(/^## (T\d+) - #(\d+)/gm)) sections.push({ task: m[1], issue: Number(m[2]) });
  return { rows, sections };
}

export function checkPages(roadmap, progress) {
  const problems = [];
  const twice = list => [...new Set(list.filter((x, i) => list.indexOf(x) !== i))];
  const listed = roadmap.issues.map(i => i.n);
  for (const n of twice(listed)) problems.push(`#${n} is listed twice`);
  for (const n of twice(roadmap.closed)) problems.push(`#${n} is saved as closed twice`);
  for (const n of new Set(roadmap.closed)) if (!listed.includes(n)) problems.push(`#${n} has a saved status and is not in the list`);
  const ids = progress.rows.map(r => r.task);
  for (const task of twice(ids)) {
    problems.push(`task ${task} is used by ${progress.rows.filter(r => r.task === task).map(r => '#' + r.issue).join(' and ')}`);
  }
  const last = Math.max(0, ...ids.map(id => Number(id.slice(1))));
  for (let k = 1; k <= last; k++) if (!ids.includes('T' + k)) problems.push(`task T${k} is missing from the table`);
  for (const s of progress.sections) {
    if (!progress.rows.some(r => r.task === s.task && r.issue === s.issue)) problems.push(`section ${s.task} has no row for #${s.issue}`);
  }
  // next rule
  return problems;
}
