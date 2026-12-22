// Checks docs/requirements-specification.md: coverage of use cases, rules and issues, and the stated numbers.
// The list of issues is read from the list embedded in docs/roadmap.html (checked against GitHub in evidence/03).
import { readFileSync } from 'node:fs';
const t = readFileSync('docs/requirements-specification.md', 'utf8');
let bad = 0; const fail = m => { console.log('PROBLEM: ' + m); bad++; };
const fr = [...t.matchAll(/^\| (FR-\d+) \| [^|]+ \| ([^|]+) \| ([^|]+) \| (Met|Partial|Planned) \| ([^|]+) \|$/gm)];
const ucs = new Set(fr.flatMap(m => m[2].match(/UC-\d+/g) || []));
const ucDefined = [...readFileSync('docs/business-use-cases.md', 'utf8').matchAll(/^### (UC-\d+)/gm)].map(m => m[1]);
for (const u of ucDefined) if (!ucs.has(u)) fail(u + ' has no functional requirement');
for (const m of fr) if (!/UC-\d+/.test(m[2])) fail(m[1] + ' traces to no use case');
for (const m of fr) { if (m[4] === 'Met' && !/MotorcycleRental\//.test(m[5])) fail(m[1] + ' is Met with no place in the code'); if (m[4] !== 'Met' && !/#\d+/.test(m[5])) fail(m[1] + ' is ' + m[4] + ' with no issue'); }
const brUsed = new Set(t.match(/BR-\d+/g)), brDefined = [...readFileSync('docs/process.md', 'utf8').matchAll(/^\| (BR-\d+) \|/gm)].map(m => m[1]);
for (const b of brDefined) if (!brUsed.has(b)) fail(b + ' is cited by no requirement');
const st = fr.reduce((o, m) => ((o[m[4]] = (o[m[4]] || 0) + 1), o), {});
const html = readFileSync('docs/roadmap.html', 'utf8'); const a = html.indexOf('var ISSUES = ') + 13;
const issues = JSON.parse(html.slice(a, html.indexOf('];\n', a) + 1)).map(i => i.n);
const tables = t.split('## 5. Findings')[0];
const traced = new Set([...tables.matchAll(/#(\d+)/g)].map(m => +m[1]));
for (const n of traced) if (!issues.includes(n)) fail('#' + n + ' is cited and is not an issue of the backlog');
const untraced = issues.filter(n => !traced.has(n)).sort((x, y) => x - y);
console.log('functional requirements: ' + fr.length + ' ' + JSON.stringify(st));
console.log('use cases covered: ' + ucs.size + ' of ' + ucDefined.length + '; rules cited: ' + brDefined.filter(b => brUsed.has(b)).length + ' of ' + brDefined.length);
console.log('issues: ' + issues.length + '; traced: ' + (issues.length - untraced.length) + '; not traced: ' + untraced.join(' '));
const stated = t.match(/\| (\d+) met, (\d+) partial, (\d+) planned \|/).slice(1).map(Number);
if (stated.join() !== [st.Met, st.Partial, st.Planned].join()) fail('stated states differ');
const si = t.match(/\| (\d+) of (\d+) issues trace to a requirement; (\d+) are listed/).slice(1).map(Number);
if (si.join() !== [issues.length - untraced.length, issues.length, untraced.length].join()) fail('stated issue counts differ');
const listed = t.match(/\*\*Issues with no requirement\.\*\* (\d+) issues/)[1];
if (+listed !== untraced.length) fail('findings state ' + listed + ' issues');
console.log(bad + ' problems'); process.exit(bad ? 1 : 0);
