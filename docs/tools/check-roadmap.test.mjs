// Tests of the checker of the roadmap. Run from the repository root: node --test docs/tools/check-roadmap.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { createServer } from 'node:http';
import { mkdtempSync, mkdirSync, writeFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import * as road from './check-roadmap.mjs';

const entry = (n, m = 1) => ({ n, m, t: 'docs', title: 'issue ' + n });
const html = (issues, closed) => `<script>\nvar REPO = 'own/repo';\nvar ISSUES = ${JSON.stringify(issues)};\nvar SNAPSHOT = {date: '2026-01-01', closed: [${closed}]};\n</script>\n`;
const table = (rows, sections = []) => `# Progress\n\n## Tasks\n\n| Id | Issue | State |\n|---|---|---|\n${rows.map(([t, n]) => `| ${t} | #${n} name | done |\n`).join('')}\n${sections.map(([t, n]) => `## ${t} - #${n}\n\nText.\n\n`).join('')}`;
const pages = ({ issues = [entry(1), entry(2)], closed = [1], rows = [['T1', 1], ['T2', 2]], sections = [['T1', 1]] } = {}) =>
  road.checkPages(road.readRoadmap(html(issues, closed)), road.readProgress(table(rows, sections)));

test('a correct pair of pages has no problem', () => {
  assert.deepEqual(pages(), []);
});

test('an issue listed twice is named, and so is one saved as closed twice', () => {
  assert.deepEqual(pages({ issues: [entry(1), entry(2), entry(2)], closed: [1, 1] }),
    ['#2 is listed twice', '#1 is saved as closed twice']);
});

test('a saved status for an issue that is not in the list is named', () => {
  assert.deepEqual(pages({ closed: [1, 9] }), ['#9 has a saved status and is not in the list']);
});

test('a task id used by two rows is named with its two issues', () => {
  assert.deepEqual(pages({ rows: [['T1', 1], ['T2', 2], ['T2', 3]] }), ['task T2 is used by #2 and #3']);
});

test('a task id missing from the sequence is named', () => {
  assert.deepEqual(pages({ rows: [['T1', 1], ['T4', 2]] }), ['task T2 is missing from the table', 'task T3 is missing from the table']);
});

test('a task section with no row for its issue is named: no row, or a row under another id', () => {
  assert.deepEqual(pages({ sections: [['T3', 7], ['T1', 2]] }),
    ['section T3 has no row for #7', 'section T1 has no row for #2']);
});

test('a row of another table is not a task, and a task with no section is not a problem', () => {
  const markdown = table([['T1', 1]]) + '## Reviews\n\n| Task | Result |\n|---|---|\n| T4 | #161 passed |\n| T1 | #161 passed |\n';
  assert.deepEqual(road.checkPages(road.readRoadmap(html([entry(1)], [1])), road.readProgress(markdown)), []);
});

test('a page with no list, no saved status, an empty list or no task fails and says what could not be read', () => {
  const good = html([entry(1)], [1]);
  assert.throws(() => road.readRoadmap(good.replace('var ISSUES', 'var OTHER')), /ISSUES/);
  assert.throws(() => road.readRoadmap(good.replace('var SNAPSHOT', 'var OTHER')), /SNAPSHOT/);
  assert.throws(() => road.readRoadmap(good.replace('var REPO', 'var OTHER')), /REPO/);
  assert.throws(() => road.readRoadmap(html([], [1])), /ISSUES/);
  assert.throws(() => road.readRoadmap(html([entry(1)], [])), /SNAPSHOT/);
  assert.throws(() => road.readProgress('# Progress\n'), /row of tasks/);
});

test('every problem is told, not only the first', () => {
  assert.equal(pages({ issues: [entry(1), entry(1)], closed: [9], rows: [['T2', 1]], sections: [['T2', 5]] }).length, 4);
});

const gh = (n, closed = false, m = 1) => ({ n, closed, m });
const roadmap = (issues, closed) => ({ repo: 'own/repo', issues, closed });
const compare = (issues, closed, github, closing = []) => road.compare(roadmap(issues, closed), github, closing).map(d => d.text);

test('the same state on both sides has no difference', () => {
  assert.deepEqual(compare([entry(1), entry(2, 2)], [1], [gh(1, true), gh(2, false, 2), gh(3, false, null), gh(4, true, null)]), []);
});

test('an issue of a milestone that is not in the list is named', () => {
  assert.deepEqual(compare([entry(1)], [], [gh(1), gh(7, false, 2)]), ['#7 is in Milestone 2 on GitHub and is not in the list']);
});

test('an issue in another milestone, or in none, is named', () => {
  assert.deepEqual(compare([entry(1, 1), entry(2, 0)], [], [gh(1, false, 2), gh(2, false, null)]),
    ['#1 is listed in Milestone 1 and is in Milestone 2 on GitHub', '#2 is listed in Milestone 0 and has no milestone on GitHub']);
});

test('a saved status that is not the real one is named, in both directions', () => {
  assert.deepEqual(compare([entry(1), entry(2)], [1], [gh(1), gh(2, true)]),
    ['#1 is saved as closed and is open on GitHub', '#2 is closed on GitHub and is not saved as closed']);
});

test('an entry whose number is not an issue of GitHub is named', () => {
  assert.deepEqual(compare([entry(1), entry(99)], [], [gh(1)]), ['#99 is in the list and is not an issue of GitHub']);
});

test('the closing words of a pull request are the ones GitHub accepts, for this repository', () => {
  const body = 'close #1 Closes #2 CLOSED: #3 fix #4, fixes: #5 Fixed #6 resolve #7 RESOLVES #8 resolved own/repo#9 closes Own/Repo#10';
  assert.deepEqual(road.closedBy(body, 'own/repo'), [1, 2, 3, 4, 5, 6, 7, 8, 9, 10]);
  assert.deepEqual(road.closedBy('#12, encloses #13, hotfix #14, closes other/repo#15, closes #16th', 'own/repo'), []);
  assert.deepEqual(road.closedBy(null, 'own/repo'), []);
});

test('an issue the pull request closes counts as closed', () => {
  assert.deepEqual(compare([entry(1)], [1], [gh(1)], [1]), []);
  assert.deepEqual(compare([entry(1)], [], [gh(1)], [1]), ['#1 is closed on GitHub and is not saved as closed']);
});

// Part 2 of a pull request: the head of the pages against GitHub, and what it changes against its base.
function check({ base = [[entry(1)], [1]], head = base, github = [gh(1, true)] } = {}) {
  const before = base && roadmap(...base), after = roadmap(...head);
  return road.report(road.compare(after, github), before && road.touchedBy(before, after));
}

test('a difference the pull request does not touch is a warning that names it', () => {
  const r = check({ github: [gh(1), gh(2)] });
  assert.deepEqual(r.problems, []);
  assert.deepEqual(r.warnings, ['#1 is saved as closed and is open on GitHub', '#2 is in Milestone 1 on GitHub and is not in the list']);
});

test('a wrong entry added by the pull request is a problem', () => {
  const r = check({ head: [[entry(1), entry(99)], [1]] });
  assert.deepEqual(r, { problems: ['#99 is in the list and is not an issue of GitHub'], warnings: [] });
});

test('a false status saved by the pull request is a problem, and so is an entry it removes', () => {
  const saved = check({ base: [[entry(1)], []], head: [[entry(1)], [1]], github: [gh(1)] });
  assert.deepEqual(saved.problems, ['#1 is saved as closed and is open on GitHub']);
  const unsaved = check({ base: [[entry(1)], [1]], head: [[entry(1)], []] });
  assert.deepEqual(unsaved.problems, ['#1 is closed on GitHub and is not saved as closed']);
  const removed = check({ base: [[entry(1), entry(2)], [1]], head: [[entry(1)], [1]], github: [gh(1, true), gh(2)] });
  assert.deepEqual(removed.problems, ['#2 is in Milestone 1 on GitHub and is not in the list']);
});

test('a pull request that corrects an old difference has no problem', () => {
  assert.deepEqual(check({ base: [[entry(1)], []], head: [[entry(1)], [1]] }), { problems: [], warnings: [] });
});

test('a list only put in another order touches no issue', () => {
  const before = roadmap([entry(1), entry(2)], [1, 2]), after = roadmap([entry(2), entry(1)], [2, 1]);
  assert.deepEqual([...road.touchedBy(before, after)], []);
});

test('a problem and a warning together are both told', () => {
  const r = check({ head: [[entry(1), entry(99)], [1]], github: [gh(1)] });
  assert.equal(r.problems.length, 1);
  assert.equal(r.warnings.length, 1);
});

test('with no base, every difference is a problem', () => {
  const r = check({ base: null, head: [[entry(1)], []], github: [gh(1, true), gh(2)] });
  assert.equal(r.problems.length, 2);
  assert.deepEqual(r.warnings, []);
});

// GitHub made for the test: an issue as the list answers it, and a fetch that answers from memory.
const item = (number, { state = 'open', milestone = 1, pull = false } = {}) => ({
  number, state,
  milestone: milestone === null ? null : { number: milestone + 1, title: `Milestone ${milestone}: name` },
  ...(pull ? { pull_request: {} } : {}),
});
const json = (body, status = 200) => new Response(typeof body === 'string' ? body : JSON.stringify(body), { status });
const fetchOf = ({ issues = [[item(1)]], pull = () => json({ body: 'Closes #1' }), calls = [] } = {}) => async (url, options) => {
  calls.push({ url, headers: options.headers });
  if (url.includes('/pulls/')) return pull();
  const page = issues[Number(new URL(url).searchParams.get('page')) - 1];
  return typeof page === 'function' ? page() : json(page);
};
const read = (options = {}, more = {}) => road.readGitHub({ fetch: fetchOf(options), api: 'http://gh', repo: 'own/repo', pull: 5, ...more });

test('two pages are read to the end, and pull requests are left out', async () => {
  const hundred = Array.from({ length: 100 }, (_, k) => item(k + 1, { pull: k > 0 }));
  const calls = [];
  const result = await read({ issues: [hundred, [item(101, { state: 'closed', milestone: null })]], calls });
  assert.deepEqual(result, { issues: [gh(1), gh(101, true, null)], body: 'Closes #1' });
  assert.match(calls[0].url, /^http:\/\/gh\/repos\/own\/repo\/issues\?state=all&sort=created&direction=asc&per_page=100&page=1$/);
  const empty = [];
  await read({ issues: [hundred, []], calls: empty });
  assert.equal(empty.filter(c => c.url.includes('page=2')).length, 1);
});

test('when GitHub never answers, the time limit gives "not compared" with the reason', async () => {
  const never = (url, { signal }) => new Promise((_, reject) => {
    const alive = setInterval(() => {}, 1000);
    const late = setTimeout(() => { clearInterval(alive); reject(new Error('no time limit was asked')); }, 2000);
    signal?.addEventListener('abort', () => { clearInterval(alive); clearTimeout(late); reject(signal.reason); });
  });
  const result = await read({}, { fetch: never, timeout: 20 });
  assert.match(result.notCompared, /timeout/i);
});

test('when the second page fails, nothing of what was read is kept', async () => {
  const hundred = Array.from({ length: 100 }, (_, k) => item(k + 1));
  const result = await read({ issues: [hundred, () => { throw new TypeError('connection lost'); }] });
  assert.deepEqual(result, { notCompared: 'connection lost' });
});

test('when the body of the pull request is not answered, nothing is compared', async () => {
  const result = await read({ pull: () => json({ message: 'Not Found' }, 404) });
  assert.deepEqual(result, { notCompared: 'GitHub answered 404' });
});

test('a refusal, an error, a page of HTML or a list with no issue is "not compared" with the reason', async () => {
  for (const status of [401, 403, 404, 500]) {
    assert.deepEqual(await read({ issues: [() => json({}, status)] }), { notCompared: `GitHub answered ${status}` });
  }
  for (const page of [() => json('<html></html>'), () => json({ message: 'x' }), () => json([null]), [], [item(1, { pull: true })]]) {
    assert.ok((await read({ issues: [page] })).notCompared, String(page));
  }
  assert.ok((await read({ pull: () => json([]) })).notCompared);
});

test('the token is sent when there is one, and is not told', async () => {
  const calls = [];
  const result = await read({ calls, pull: () => { throw new Error('refused'); } }, { token: 'made-up-value' });
  assert.ok(calls.every(c => c.headers.authorization === 'Bearer made-up-value'));
  assert.doesNotMatch(JSON.stringify(result), /made-up-value/);
  const without = [];
  await read({ calls: without });
  assert.ok(without.every(c => !('authorization' in c.headers)));
});

// The command, run on pages written in a folder of its own, against a server on the loopback address.
const SCRIPT = fileURLToPath(new URL('./check-roadmap.mjs', import.meta.url));

async function command(args, { issues = [item(1, { state: 'closed' })], body = '', status = 200, head = [[entry(1)], [1]], base, actions = false, rows = [['T1', 1]] } = {}) {
  const server = createServer((request, response) => {
    response.writeHead(status);
    response.end(JSON.stringify(request.url.includes('/pulls/') ? { body } : issues));
  });
  await new Promise(done => server.listen(0, '127.0.0.1', done));
  const dir = mkdtempSync(join(tmpdir(), 'roadmap-'));
  try {
    mkdirSync(join(dir, 'docs/milestone-1'), { recursive: true });
    writeFileSync(join(dir, 'docs/roadmap.html'), html(...head));
    writeFileSync(join(dir, 'docs/milestone-1/roadmap-andamento.md'), table(rows));
    if (base) writeFileSync(join(dir, 'base.html'), html(...base));
    const env = { ...process.env, GITHUB_ACTIONS: String(actions), GITHUB_TOKEN: '' };
    const api = args.includes('--against-github') ? ['--api', `http://127.0.0.1:${server.address().port}`] : [];
    const child = spawn(process.execPath, [SCRIPT, ...args, ...api], { cwd: dir, env });
    let out = '';
    child.stdout.on('data', d => out += d);
    child.stderr.on('data', d => out += d);
    const code = await new Promise(done => child.on('close', done));
    return { code, out };
  } finally {
    server.close();
    rmSync(dir, { recursive: true, force: true });
  }
}
const PR = ['--against-github', '--base', 'base.html', '--pull', '5'];

test('for a pull request with GitHub not answering, the command passes and says "not compared"', async () => {
  const { code, out } = await command(PR, { status: 500, base: [[entry(1)], [1]] });
  assert.equal(code, 0, out);
  assert.match(out, /WARNING: not compared: GitHub answered 500/);
  assert.doesNotMatch(out, /0 problems|0 differences/);
});

test('the full comparison with GitHub not answering fails with the reason', async () => {
  const { code, out } = await command(['--against-github'], { status: 403 });
  assert.equal(code, 1, out);
  assert.match(out, /PROBLEM: not compared: GitHub answered 403/);
  assert.doesNotMatch(out, /0 problems|0 differences/);
});

test('the full comparison names every difference, fails, and says the same when run again', async () => {
  const issues = [item(1), item(2), item(3)];
  const first = await command(['--against-github'], { issues });
  assert.equal(first.code, 1, first.out);
  for (const n of [1, 2, 3]) assert.match(first.out, new RegExp(`PROBLEM: #${n} `));
  assert.match(first.out, /3 problems, 0 warnings/);
  assert.deepEqual(await command(['--against-github'], { issues }), first);
  const same = await command(['--against-github']);
  assert.equal(same.code, 0, same.out);
});

test('a pull request fails for what it changes, and passes when it closes what it saves', async () => {
  const issues = [item(1)];
  const wrong = await command(PR, { issues, base: [[entry(1)], [9]] });
  assert.equal(wrong.code, 1, wrong.out);
  assert.match(wrong.out, /PROBLEM: #1 is saved as closed and is open on GitHub \(if this pull request closes it, write Closes #1 in its body and run the job again\)/);
  const closing = await command(PR, { issues, base: [[entry(1)], [9]], body: 'Closes #1' });
  assert.equal(closing.code, 0, closing.out);
});

test('a base that cannot be read, or only one of --base and --pull, fails saying which', async () => {
  const missing = await command(['--against-github', '--base', 'none.html', '--pull', '5']);
  assert.equal(missing.code, 1, missing.out);
  assert.match(missing.out, /none\.html/);
  for (const [args, lacking] of [[['--base', 'base.html'], '--pull'], [['--pull', '5'], '--base']]) {
    const { code, out } = await command(['--against-github', ...args], { base: [[entry(1)], [1]] });
    assert.equal(code, 1, out);
    assert.match(out, new RegExp(`PROBLEM: .*${lacking} is missing`));
  }
});

test('the command with no option checks the pages by themselves', async () => {
  assert.equal((await command([])).code, 0);
  const { code, out } = await command([], { head: [[entry(1), entry(1)], [1]] });
  assert.equal(code, 1, out);
  assert.match(out, /PROBLEM: #1 is listed twice/);
});

test('on GitHub Actions there is one annotation of each kind with every number; outside it there is none', async () => {
  const run = actions => command(PR, { issues: [item(1), item(2), item(3)], base: [[entry(1)], [9]], actions });
  const { out } = await run(true);
  assert.deepEqual(out.split(/\r?\n/).filter(l => l.startsWith('::')), ['::error::Roadmap: #1', '::warning::Roadmap: #2, #3']);
  assert.doesNotMatch((await run(false)).out, /^::/m);
  // A finding about two issues names both: a task id used by #1 and #2.
  const twice = await command([], { rows: [['T1', 1], ['T1', 2]], actions: true });
  assert.match(twice.out, /^::error::Roadmap: #1, #2\r?$/m);
});

test('no text that comes from GitHub is told when its answer is not JSON', async () => {
  const result = await read({ issues: [() => json('<title>from GitHub</title>')] });
  assert.deepEqual(result, { notCompared: 'the answer is not JSON' });
});

test('on GitHub Actions "not compared" is annotated too', async () => {
  const { out } = await command(PR, { status: 500, base: [[entry(1)], [1]], actions: true });
  assert.match(out, /^::warning::Roadmap: not compared: GitHub answered 500/m);
});
