// Checks README.md: every repository path and relative link it cites exists, every endpoint it lists is a route
// of a controller (and the other way round), and no claim of completeness or readiness is left.
import { readFileSync, existsSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
const t = readFileSync('README.md', 'utf8');
let bad = 0; const fail = m => { console.log('PROBLEM: ' + m); bad++; };
const paths = [...new Set([...t.matchAll(/`((?:MotorcycleRental|docs)\/[^`\s]+)`/g)].map(m => m[1]))];
for (const p of paths) if (!existsSync(p)) fail('path not found: ' + p);
const links = [...new Set([...t.matchAll(/\]\(([^)#]+)\)/g)].map(m => m[1]).filter(l => !/^https?:/.test(l)))];
for (const l of links) if (!existsSync(l)) fail('link not found: ' + l);
console.log('paths cited: ' + paths.length + '; relative links: ' + links.length);
const walk = d => readdirSync(d, { withFileTypes: true }).flatMap(e => e.isDirectory() ? walk(join(d, e.name)) : [join(d, e.name)]);
const routes = [];
for (const f of walk('MotorcycleRental/src/MotorcycleRental.Api/Controllers').filter(f => f.endsWith('Controller.cs'))) {
  const s = readFileSync(f, 'utf8'); const base = (s.match(/\[Route\("([^"]+)"\)\]/) || [])[1];
  if (!base || base.includes('[controller]')) continue;
  for (const m of s.matchAll(/\[Http(Get|Post|Put|Delete)(?:\("([^"]*)"\))?\]/g)) routes.push(m[1].toUpperCase() + ' /' + base + (m[2] ? '/' + m[2] : ''));
}
const listed = [...t.matchAll(/^\| (GET|POST|PUT|DELETE) \| `([^`]+)` \|/gm)].map(m => m[1] + ' ' + m[2]).filter(r => r !== 'GET /health');
for (const r of listed) if (!routes.includes(r)) fail('endpoint in the README and not in a controller: ' + r);
for (const r of routes) if (!listed.includes(r)) fail('route of a controller missing from the README: ' + r);
console.log('routes in controllers: ' + routes.length + '; endpoints listed: ' + listed.length + ' (plus /health)');
if (!/MapHealthChecks\("\/health"\)/.test(readFileSync('MotorcycleRental/src/MotorcycleRental.Api/Program.cs', 'utf8'))) fail('/health is not mapped');
const plate = new RegExp(readFileSync('MotorcycleRental/src/MotorcycleRental.Domain/ValueObjects/Plate.cs', 'utf8').match(/@"(\^[^"]+\$)"/)[1]);
const plates = [...t.matchAll(/"plate": "([^"]+)"/g)].map(m => m[1]);
for (const p of plates) if (!plate.test(p)) fail('sample plate rejected by the validation: ' + p);
console.log('sample plates: ' + plates.join(' ') + ' against ' + plate.source);
for (const w of [/100\s?%/, /produ[cç][aã]o/i, /production/i, /polly/i, /robust/i, /escal[aá]vel/i]) if (w.test(t)) fail('forbidden claim: ' + w.source);
console.log('lines: ' + t.split('\n').length);
console.log(bad + ' problems'); process.exit(bad ? 1 : 0);
