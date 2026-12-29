// Checks the roadmap pages by themselves (no option) and against GitHub (--against-github).
// Usage, from the repository root:
//   node docs/tools/check-roadmap.mjs                                       the pages by themselves, no network
//   node docs/tools/check-roadmap.mjs --against-github --base <html> --pull <n>   fails for what the pull request changes
//   node docs/tools/check-roadmap.mjs --against-github                      every difference fails
// --api <url> replaces the address of GitHub; GITHUB_TOKEN is optional. Exit code 1 on a problem.

import { readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';

export function readRoadmap(html) {
  const line = name => {
    const value = html.match(new RegExp('^var ' + name + ' = (.*?);?\\r?$', 'm'))?.[1];
    if (!value) throw new Error(`the roadmap has no line "var ${name}"`);
    return value;
  };
  const list = (name, text) => {
    let value;
    try { value = JSON.parse(text); } catch { /* told below */ }
    if (!Array.isArray(value) || !value.length) throw new Error(`the ${name} of the roadmap is not a list with something in it`);
    return value;
  };
  return {
    repo: line("REPO").slice(1, -1),
    issues: list("ISSUES", line("ISSUES")),
    closed: list("SNAPSHOT", line("SNAPSHOT").match(/closed: (\[.*?\])/)?.[1]),
  };
}

export function readProgress(markdown) {
  const rows = [], sections = [];
  const tasks = markdown.match(/^## Tasks$([\s\S]*?)(?=^## |(?![\s\S]))/m)?.[1] ?? "";
  for (const m of tasks.matchAll(/^\| (T\d+) \| #(\d+)/gm)) rows.push({ task: m[1], issue: Number(m[2]) });
  for (const m of markdown.matchAll(/^## (T\d+) - #(\d+)/gm)) sections.push({ task: m[1], issue: Number(m[2]) });
  if (!rows.length) throw new Error('the progress page has no row of tasks under "## Tasks"');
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
  return problems;
}

export function compare(roadmap, github, closing = []) {
  const differences = [];
  const tell = (issue, what) => differences.push({ issue, text: `#${issue} ${what}` });
  const listed = new Map(roadmap.issues.map(i => [i.n, i]));
  for (const i of github) {
    if (i.m !== null && !listed.has(i.n)) tell(i.n, `is in Milestone ${i.m} on GitHub and is not in the list`);
    const entry = listed.get(i.n);
    if (entry && entry.m !== i.m) {
      tell(i.n, `is listed in Milestone ${entry.m} and ${i.m === null ? 'has no milestone' : `is in Milestone ${i.m}`} on GitHub`);
    }
    if (!entry) continue;
    const saved = roadmap.closed.includes(i.n);
    const closed = i.closed || closing.includes(i.n);
    if (saved && !closed) tell(i.n, 'is saved as closed and is open on GitHub');
    if (!saved && closed) tell(i.n, 'is closed on GitHub and is not saved as closed');
  }
  const known = new Set(github.map(i => i.n));
  for (const n of listed.keys()) if (!known.has(n)) tell(n, 'is in the list and is not an issue of GitHub');
  return differences;
}

// The words of "Linking a pull request to an issue using a keyword" of the GitHub docs, with an optional colon.
export function closedBy(body, repo) {
  const found = (body || '').matchAll(/(?<![\w-])(?:close[sd]?|fix(?:es|ed)?|resolve[sd]?):?\s+([\w.-]+\/[\w.-]+)?#(\d+)(?!\w)/gi);
  return [...found].filter(m => !m[1] || m[1].toLowerCase() === repo.toLowerCase()).map(m => Number(m[2]));
}

// The numbers whose entry was added, removed or changed, or that entered or left the saved status.
export function touchedBy(base, head) {
  const before = new Map(base.issues.map(i => [i.n, JSON.stringify(i)]));
  const after = new Map(head.issues.map(i => [i.n, JSON.stringify(i)]));
  const numbers = [...before.keys(), ...after.keys(), ...base.closed, ...head.closed];
  return new Set(numbers.filter(n => before.get(n) !== after.get(n) || base.closed.includes(n) !== head.closed.includes(n)));
}


export function report(differences, touched) {
  const texts = fails => differences.filter(d => (!touched || touched.has(d.issue)) === fails).map(d => d.text);
  return { problems: texts(true), warnings: texts(false) };
}

// Every issue of the repository, and the body of the pull request when there is one.
export async function readGitHub({ fetch, api, repo, pull, token, timeout = 30000 }) {
  // One time limit for all the requests together, and no retry.
  const signal = AbortSignal.timeout(timeout);
  const headers = { accept: 'application/vnd.github+json', 'user-agent': 'check-roadmap', ...(token && { authorization: `Bearer ${token}` }) };
  // Only a failure to read is "not compared"; an error of the program goes on to the caller.
  const get = async path => {
    try {
      const response = await fetch(`${api}/repos/${repo}/${path}`, { headers, signal });
      if (response.status !== 200) throw new NotRead(`GitHub answered ${response.status}`);
      return await response.json().catch(error => {
        // The message of a parse error quotes the answer.
        throw error instanceof SyntaxError ? new NotRead('the answer is not JSON') : error;
      });
    } catch (error) {
      if (error instanceof NotRead) throw error;
      throw new NotRead(error.cause?.code ?? error.message);
    }
  };
  try {
    return await readAll(get, pull);
  } catch (error) {
    if (!(error instanceof NotRead)) throw error;
    return { notCompared: error.message };
  }
}

class NotRead extends Error {}

async function readAll(get, pull) {
  const all = [];
  for (let page = 1, data = []; page === 1 || data.length === 100; page++) {
    data = await get(`issues?state=all&sort=created&direction=asc&per_page=100&page=${page}`);
    if (!Array.isArray(data) || !data.every(i => Number.isInteger(i?.number))) throw new NotRead('the answer is not a list of issues');
    all.push(...data);
  }
  const issues = all.filter(i => !i.pull_request).map(i => ({
    n: i.number, closed: i.state === 'closed', m: i.milestone ? Number(i.milestone.title.match(/^Milestone (\d+)/)?.[1]) : null,
  }));
  if (!issues.length) throw new NotRead('GitHub answered no issue');
  const answer = pull ? await get(`pulls/${pull}`) : { body: null };
  if (typeof answer?.body !== 'string' && answer?.body !== null) throw new NotRead('the answer is not a pull request');
  return { issues, body: answer.body };
}

function tell(problems, warnings, what) {
  for (const p of problems) console.log(`PROBLEM: ${p}`);
  for (const w of warnings) console.log(`WARNING: ${w}`);
  if (process.env.GITHUB_ACTIONS === 'true') {
    // One annotation of each kind: GitHub shows only ten of each for a step.
    for (const [level, texts] of [['error', problems], ['warning', warnings]]) {
      const numbers = texts.flatMap(t => t.match(/#\d+/g) ?? [t]);
      if (texts.length) console.log(`::${level}::Roadmap: ${[...new Set(numbers)].join(', ')}`);
    }
  }
  console.log(`${what}: ${problems.length} problems, ${warnings.length} warnings`);
  return problems.length ? 1 : 0;
}

async function main(args) {
  const option = name => args.includes(name) ? args[args.indexOf(name) + 1] : undefined;
  const page = path => readFileSync(path, 'utf8');
  const roadmap = readRoadmap(page('docs/roadmap.html'));
  if (!args.includes('--against-github')) {
    const progress = readProgress(page('docs/milestone-1/roadmap-andamento.md'));
    return tell(checkPages(roadmap, progress), [], `${roadmap.issues.length} listed issues, ${progress.rows.length} tasks`);
  }
  const base = option('--base');
  if (!base !== !option('--pull')) return tell([`${base ? '--pull' : '--base'} is missing: the two go together`], [], 'not compared');
  // Read before GitHub: a base that cannot be read is never "nothing changed".
  const before = base && readRoadmap(page(base));
  const github = await readGitHub({ fetch, api: option('--api') ?? 'https://api.github.com', repo: roadmap.repo, pull: option('--pull'), token: process.env.GITHUB_TOKEN });
  if (github.notCompared) {
    console.log(`${base ? 'WARNING' : 'PROBLEM'}: not compared: ${github.notCompared}`);
    if (process.env.GITHUB_ACTIONS === 'true') console.log(`::${base ? 'warning' : 'error'}::Roadmap: not compared: ${github.notCompared}`);
    return base ? 0 : 1;
  }
  const closing = closedBy(github.body, roadmap.repo);
  const { problems, warnings } = report(compare(roadmap, github.issues, closing), before && touchedBy(before, roadmap));
  const hint = p => base ? p.replace(/^#(\d+) is saved as closed and is open.*/, '$& (if this pull request closes it, write Closes #$1 in its body and run the job again)') : p;
  return tell(problems.map(hint), warnings, `compared ${roadmap.issues.length} listed issues`);
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) process.exitCode = await main(process.argv.slice(2));
