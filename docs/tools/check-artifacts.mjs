// Checks the artifacts of the method: identifiers, references between pages, stated counts and traces.
// Usage: node docs/tools/check-artifacts.mjs [page.md ...]   (default: every .md directly under docs/ and docs/milestone-N/)
// Exit code 1 when a reference is broken, a kind is owned by two pages, a stated count is wrong
// or an item has no trace to the previous artifact.
//
// Conventions it reads:
// - a page OWNS a kind of identifier when it states its count in a line "Counts by identifier: BR 22, UC 15";
// - in the page that owns its kind, an identifier is DEFINED where it opens a table row ("| BR-01 | ...")
//   or a heading ("### UC-01 ..."); anywhere else, and in every other page, it is a reference;
// - the stated counts are compared with the definitions;
// - the trace of an item is looked for in its row, or in its section when it is defined by a heading.
import { readFileSync, readdirSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const KINDS = ['BR', 'UC', 'FR', 'NFR', 'DR', 'RK', 'SUC', 'FT', 'UT', 'COL'];
const ID = new RegExp('(?<![A-Z])(' + KINDS.join('|') + ')-\\d+(?![\\d-])', 'g');
const DEFINITION = new RegExp('^(?:\\| |(#{2,6}) )((?:' + KINDS.join('|') + ')-\\d+)\\b');
const kindOf = id => id.split('-')[0];

// Which kinds each kind must point to. An item needs at least one of them.
export const PROJECT_TRACE = { FR: ['UC', 'BR'], RK: ['FR', 'NFR', 'DR'], SUC: ['UC'], FT: ['SUC', 'FR', 'NFR'], UT: ['SUC'], COL: ['SUC'] };

export function checkArtifacts(pages, options = {}) {
  const problems = [];
  const definedIn = {};
  const blocks = {};
  const owner = {};
  const stated = {};
  for (const [name, text] of Object.entries(pages)) {
    const line = text.match(/^Counts by identifier: (.+)$/m);
    if (!line) continue;
    for (const m of line[1].matchAll(/([A-Z]+) (\d+)/g)) {
      if (owner[m[1]]) problems.push(m[1] + ' is owned by ' + owner[m[1]] + ' and by ' + name);
      else { owner[m[1]] = name; stated[m[1]] = Number(m[2]); }
    }
  }
  for (const [name, text] of Object.entries(pages)) {
    const lines = text.split('\n');
    lines.forEach((line, i) => {
      const m = line.match(DEFINITION);
      if (!m) return;
      const id = m[2];
      if (owner[kindOf(id)] !== name) return;
      definedIn[id] = name;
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
  for (const kind of Object.keys(stated).sort()) {
    const found = counts[kind] || 0;
    if (found !== stated[kind]) problems.push(owner[kind] + ': states ' + kind + ' ' + stated[kind] + ', found ' + found);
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
  const folders = ['docs', ...readdirSync('docs').filter(d => /^milestone-\d+$/.test(d)).sort().map(d => 'docs/' + d)];
  const files = process.argv.length > 2 ? process.argv.slice(2) : folders.flatMap(d => readdirSync(d).filter(f => f.endsWith('.md')).sort().map(f => d + '/' + f));
  const pages = Object.fromEntries(files.map(f => [f, readFileSync(f, 'utf8')]));
  const { counts, problems } = checkArtifacts(pages, { trace: PROJECT_TRACE });
  console.log(files.length + ' pages read');
  console.log('definitions: ' + (Object.entries(counts).map(([k, n]) => k + ' ' + n).join(', ') || 'none'));
  for (const p of problems) console.log('PROBLEM: ' + p);
  console.log(problems.length + ' problems');
  process.exit(problems.length ? 1 : 0);
}
