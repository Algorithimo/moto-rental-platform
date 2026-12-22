// Checks docs/test-plan.md against docs/risk-analysis.md and the issue list of docs/roadmap.html.
import { readFileSync, existsSync } from 'node:fs';
const t = readFileSync('docs/test-plan.md', 'utf8'), r = readFileSync('docs/risk-analysis.md', 'utf8');
let bad = 0; const fail = m => { console.log('PROBLEM: ' + m); bad++; };
const high = [...r.matchAll(/^\| (RK-\d+) \|.*\| (\d) High \|/gm)].map(m => [m[1], m[2]]);
const planned = [...t.matchAll(/^\| (RK-\d+) \| (\d) \| ([^|]+) \| ([^|]+) \| ([^|]+) \|$/gm)];
for (const [id, e] of high) { const p = planned.find(m => m[1] === id); if (!p) fail(id + ' is high and has no planned test'); else if (p[2] !== e) fail(id + ' exposure differs'); }
for (const m of planned) if (!high.find(h => h[0] === m[1])) fail(m[1] + ' is planned here and is not a high risk');
if (planned.map(m => m[1]).join() !== high.map(h => h[0]).join()) fail('order differs from the register');
const noIssue = planned.filter(m => !/#\d+/.test(m[5])).map(m => m[1]);
console.log('high risks: ' + high.length + '; rows in section 4: ' + planned.length + '; rows with no issue: ' + (noIssue.join(' ') || 'none'));
const html = readFileSync('docs/roadmap.html', 'utf8'); const a = html.indexOf('var ISSUES = ') + 13;
const issues = JSON.parse(html.slice(a, html.indexOf('];\n', a) + 1)).map(i => i.n);
const cited = [...new Set([...t.matchAll(/#(\d+)/g)].map(m => +m[1]))].sort((x, y) => x - y);
for (const n of cited) if (!issues.includes(n)) fail('#' + n + ' is not an issue of the backlog');
console.log('issues cited: ' + cited.length + ', all in the backlog: ' + cited.every(n => issues.includes(n)));
const levels = [...t.matchAll(/^\| (Unit|Integration|API|End to end) \| [^|]+ \| [^|]+ \| ([^|]+) \|$/gm)];
for (const l of levels) if (!/#\d+/.test(l[2])) fail('level ' + l[1] + ' names no issue');
console.log('levels of the pyramid: ' + levels.length);
const st = t.match(/\| High risks \| Planned tests \| (\d+) of (\d+) have a row/).slice(1).map(Number);
if (st[0] !== planned.length || st[1] !== high.length) fail('stated counts differ');
let links = 0; for (const m of t.matchAll(/\]\(([^)#]+)\)/g)) { links++; if (!existsSync('docs/' + m[1])) fail('broken link ' + m[1]); }
console.log('relative links: ' + links);
console.log(bad + ' problems'); process.exit(bad ? 1 : 0);
