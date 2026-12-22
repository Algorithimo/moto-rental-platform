// Checks the artifacts of the method: identifiers, references between pages, stated counts and traces.
// Usage: node docs/tools/check-artifacts.mjs [page.md ...]   (default: every .md directly under docs/)
// Exit code 1 when a reference is broken, an identifier is defined in two pages, a stated count is wrong
// or an item has no trace to the previous artifact.
//
// Conventions it reads:
// - an identifier is DEFINED where it opens a table row ("| BR-01 | ...") or a heading ("### UC-01 ...");
//   anywhere else it is a reference;
// - a page may state counts in a line "Counts by identifier: BR 22, UC 15"; they are compared with the definitions;
// - the trace of an item is looked for in its row, or in its section when it is defined by a heading.
import { readFileSync, readdirSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const KINDS = ['BR', 'UC', 'FR', 'NFR', 'DR', 'RK', 'SUC', 'FT', 'UT'];
const ID = new RegExp('(?<![A-Z])(' + KINDS.join('|') + ')-\\d+(?![\\d-])', 'g');
const DEFINITION = new RegExp('^(?:\\| |(#{2,6}) )((?:' + KINDS.join('|') + ')-\\d+)\\b');
const kindOf = id => id.split('-')[0];

// Which kinds each kind must point to. An item needs at least one of them.
export const PROJECT_TRACE = { FR: ['UC', 'BR'], RK: ['FR', 'NFR', 'DR'], SUC: ['UC'], FT: ['SUC', 'FR', 'NFR'], UT: ['SUC'] };

export function checkArtifacts(pages, options = {}) {
  const problems = [];
  const definedIn = {};
  const blocks = {};
  for (const [name, text] of Object.entries(pages)) {
    const lines = text.split('\n');
    lines.forEach((line, i) => {
      const m = line.match(DEFINITION);
      if (!m) return;
      const id = m[2];
      if (definedIn[id] && definedIn[id] !== name) problems.push(id + ' is defined in ' + definedIn[id] + ' and in ' + name);
      definedIn[id] = definedIn[id] || name;
      let block = line;
      if (m[1]) {
        const end = lines.findIndex((l, j) => j > i && /^#{1,6} /.test(l) && l.match(/^#+/)[0].length <= m[1].length);
        block = lines.slice(i, end < 0 ? lines.length : end).join('\n');
      }
      blocks[id] = (blocks[id] || '') + '\n' + block;
    });
  }
  for (const [name, text] of Object.entries(pages)) {
    const missing = new Set();
    for (const m of text.matchAll(ID)) if (!definedIn[m[0]]) missing.add(m[0]);
    for (const id of [...missing].sort()) problems.push(name + ': ' + id + ' is referenced and not defined');
  }
  const counts = {};
  for (const id of Object.keys(definedIn).sort()) counts[kindOf(id)] = (counts[kindOf(id)] || 0) + 1;
  for (const [name, text] of Object.entries(pages)) {
    const stated = text.match(/^Counts by identifier: (.+)$/m);
    if (!stated) continue;
    for (const m of stated[1].matchAll(/([A-Z]+) (\d+)/g)) {
      const found = counts[m[1]] || 0;
      if (found !== Number(m[2])) problems.push(name + ': states ' + m[1] + ' ' + m[2] + ', found ' + found);
    }
  }
  for (const [kind, targets] of Object.entries(options.trace || {})) {
    for (const id of Object.keys(definedIn).sort()) {
      if (kindOf(id) !== kind) continue;
      const refs = [...blocks[id].matchAll(ID)].map(m => m[0]).filter(r => r !== id);
      if (!refs.some(r => targets.includes(kindOf(r)))) problems.push(definedIn[id] + ': ' + id + ' has no trace to ' + targets.join(' or '));
    }
  }
  return { counts, problems };
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const files = process.argv.length > 2 ? process.argv.slice(2) : readdirSync('docs').filter(f => f.endsWith('.md')).sort().map(f => 'docs/' + f);
  const pages = Object.fromEntries(files.map(f => [f, readFileSync(f, 'utf8')]));
  const { counts, problems } = checkArtifacts(pages, { trace: PROJECT_TRACE });
  console.log(files.length + ' pages read');
  console.log('definitions: ' + (Object.entries(counts).map(([k, n]) => k + ' ' + n).join(', ') || 'none'));
  for (const p of problems) console.log('PROBLEM: ' + p);
  console.log(problems.length + ' problems');
  process.exit(problems.length ? 1 : 0);
}
