// Recomputes docs/use-case-points.md from its own tables and compares with the numbers the page states.
import { readFileSync } from 'node:fs';
const t = readFileSync('docs/use-case-points.md', 'utf8'), uc = readFileSync('docs/business-use-cases.md', 'utf8');
let bad = 0; const fail = m => { console.log('PROBLEM: ' + m); bad++; };
const rows = re => [...t.matchAll(re)].map(m => m.slice(1));
const actors = rows(/^\| [A-Z][a-z ]+ \| (Simple|Average|Complex) \| (\d) \|/gm);
const W = { Simple: 1, Average: 2, Complex: 3 };
for (const [c, w] of actors) if (W[c] !== +w) fail('actor weight ' + w + ' for ' + c);
const UAW = actors.reduce((a, r) => a + +r[1], 0);
const ucs = rows(/^\| (UC-\d+) \| [^|]+ \| (\d+) \| (\d+) \| (\d+) \| (Simple|Average|Complex) \| (\d+) \|/gm);
for (const [id, s, e, tr, c, w] of ucs) {
  if (+s + +e !== +tr) fail(id + ' transactions');
  const exp = +tr <= 3 ? ['Simple', 5] : +tr <= 7 ? ['Average', 10] : ['Complex', 15];
  if (exp[0] !== c || exp[1] !== +w) fail(id + ' weight');
  const card = uc.split('### ' + id + ' ')[1].split(/^##+ /m)[0];
  const s2 = (card.match(/^  \d+\. /gm) || []).length, e2 = (card.match(/^  - /gm) || []).length;
  if (s2 !== +s || e2 !== +e) fail(id + ' has ' + s2 + ' steps and ' + e2 + ' exceptions in the business use cases, ' + s + ' and ' + e + ' here');
}
const UUCW = ucs.reduce((a, r) => a + +r[5], 0);
const fac = p => rows(new RegExp('^\\| ' + p + '\\d+ \\| [^|]+ \\| (-?[\\d.]+) \\| (\\d) \\|', 'gm')).reduce((a, r) => a + +r[0] * +r[1], 0);
const TS = fac('T'), ES = fac('E');
const TCF = 0.6 + 0.01 * TS, ECF = 1.4 - 0.03 * ES, UCP = (UAW + UUCW) * TCF * ECF;
const found = [actors.length, UAW, ucs.length, UUCW, TS, ES, TCF.toFixed(2), ECF.toFixed(2), (Math.round(UCP * 10) / 10).toFixed(1)];
console.log('actors ' + found[0] + ' (UAW ' + found[1] + '); use cases ' + found[2] + ' (UUCW ' + found[3] + '); technical sum ' + TS + '; environment sum ' + ES);
console.log('recomputed: TCF ' + found[6] + ', ECF ' + found[7] + ', UCP ' + found[8]);
const stated = t.match(/UCP = (\d+) × ([\d.]+) × ([\d.]+) = ([\d.]+)\./);
console.log('stated:     UUCP ' + stated[1] + ', TCF ' + stated[2] + ', ECF ' + stated[3] + ', UCP ' + stated[4]);
if (+stated[1] !== UAW + UUCW || stated[2] !== found[6] || stated[3] !== found[7] || stated[4] !== found[8]) fail('stated calculation differs');
if (!t.includes('**' + found[8] + ' use case points.**')) fail('headline differs');
const hours = t.match(/at most (\d+) hours \(.*: ([\d, and]+) per milestone\)/);
const parts = hours[2].match(/\d+/g).map(Number);
console.log('backlog hours stated ' + hours[1] + '; parts ' + parts.join('+') + ' = ' + parts.reduce((a, b) => a + b, 0));
if (parts.reduce((a, b) => a + b, 0) !== +hours[1]) fail('hours do not add up');
console.log(bad + ' problems'); process.exit(bad ? 1 : 0);
