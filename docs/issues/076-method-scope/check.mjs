// Checks docs/scope.md: steps 1..40 each covered once, no empty state, relative links resolve.
import { readFileSync, existsSync } from 'node:fs';
import { dirname, join } from 'node:path';
let bad = 0;
const scope = readFileSync('docs/scope.md', 'utf8');
const rows = scope.split('\n').filter(l => /^\| (Conception|Elaboration|Construction|Transition) \|/.test(l)).map(l => l.split('|').map(c => c.trim()));
const seen = {};
for (const r of rows) {
  const m = r[2].match(/^(\d+)(?:–(\d+))?$/); if (!m) { console.log('BAD STEPS ' + r[2]); bad++; continue; }
  for (let n = +m[1]; n <= +(m[2] || m[1]); n++) seen[n] = (seen[n] || 0) + 1;
  if (!r[7]) { console.log('EMPTY STATE at steps ' + r[2]); bad++; }
}
for (let n = 1; n <= 40; n++) if (seen[n] !== 1) { console.log('STEP ' + n + ' covered ' + (seen[n] || 0) + ' times'); bad++; }
console.log(rows.length + ' rows; steps covered: ' + Object.keys(seen).length + ' of 40');
let links = 0;
for (const f of ['docs/scope.md', 'docs/milestones.md']) {
  for (const m of readFileSync(f, 'utf8').matchAll(/\]\(([^)#]+)(#[^)]*)?\)/g)) {
    if (/^https?:/.test(m[1])) continue; links++;
    if (!existsSync(join(dirname(f), m[1]))) { console.log('BROKEN LINK ' + f + ' -> ' + m[1]); bad++; }
  }
}
console.log(links + ' relative links checked');
const nums = [...new Set([...scope.matchAll(/#(\d+)/g)].map(m => +m[1]))].sort((a, b) => a - b);
console.log('issues cited: ' + nums.join(' '));
console.log(bad + ' problems'); process.exit(bad ? 1 : 0);
