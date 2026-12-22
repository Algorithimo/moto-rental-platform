// Checks docs/risk-analysis.md: exposure = P x I, level, order, mitigation, divergences and stated counts.
import { readFileSync } from 'node:fs';
const t = readFileSync('docs/risk-analysis.md', 'utf8');
let bad = 0; const fail = m => { console.log('PROBLEM: ' + m); bad++; };
const rows = [...t.matchAll(/^\| (RK-\d+) \| [^|]+ \| (\w+) \| (\d) \| (\d) \| (\d) (High|Medium|Low) \| ([^|]+) \| ([^|]+) \| ([^|]+) \|$/gm)];
const level = e => e >= 6 ? 'High' : e >= 3 ? 'Medium' : 'Low';
let prev = 99; const n = { High: 0, Medium: 0, Low: 0 }; const divs = new Set();
for (const [, id, , p, i, e, l, req, mit, div] of rows) {
  if (+p * +i !== +e) fail(id + ' exposure');
  if (level(+e) !== l) fail(id + ' level');
  if (+e > prev) fail(id + ' is out of order'); prev = +e;
  if (!/(FR|NFR|DR)-\d+/.test(req)) fail(id + ' has no requirement');
  if (!/#\d+/.test(mit) && !/accepted|proposed/i.test(mit)) fail(id + ' has no mitigation');
  n[l]++; for (const d of div.match(/\d+/g) || []) divs.add(+d);
}
console.log('risks: ' + rows.length + ' ' + JSON.stringify(n));
const pm = readFileSync('docs/process.md', 'utf8');
const all = [...pm.matchAll(/^\| (\d+) \| /gm)].map(m => +m[1]);
const missing = all.filter(d => !divs.has(d));
console.log('divergences in the process model: ' + all.length + '; with a risk: ' + (all.length - missing.length) + '; without: ' + missing.join(' '));
for (const d of missing) if (!new RegExp('^\\| ' + d + ' \\| Not a risk', 'm').test(t)) fail('divergence ' + d + ' has no risk and no explanation');
const dist = ['High', 'Medium', 'Low'].map(l => +t.match(new RegExp('^\\| ' + l + ' \\| (\\d+) \\|$', 'm'))[1]);
if (dist.join() !== [n.High, n.Medium, n.Low].join()) fail('distribution table differs');
const st = t.match(/\| (\d+) high, (\d+) medium, (\d+) low \|/).slice(1).map(Number);
if (st.join() !== [n.High, n.Medium, n.Low].join()) fail('traceability counts differ');
const cat = t.match(/By category: (.*)\./)[1].split(', ').map(x => x.split(' '));
for (const [k, c] of cat) if (rows.filter(r => r[2] === k).length !== +c) fail('category ' + k);
if (cat.reduce((a, x) => a + +x[1], 0) !== rows.length) fail('categories do not add up');
console.log(bad + ' problems'); process.exit(bad ? 1 : 0);
