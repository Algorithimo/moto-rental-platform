// Checks every reference "path:line" of the pages given (default: the set below): the file exists and has that line.
// Prints each reference with the line it points to. Exit code 1 if any reference is broken.
import { readFileSync, existsSync, readdirSync } from 'node:fs';

// The pages read when none is given. The folder of an issue is left out: its pages are records of a moment.
const milestones = () => existsSync('docs') ? readdirSync('docs').filter(d => /^milestone-\d+$/.test(d)).sort().map(d => 'docs/' + d) : [];
const set = () => [
  ...['README.md', 'CLAUDE.md'].filter(p => existsSync(p)),
  ...['docs', 'docs/guide', 'docs/adr', ...milestones()].filter(d => existsSync(d))
    .flatMap(d => readdirSync(d).filter(f => f.endsWith('.md')).sort().map(f => d + '/' + f)),
];

let total = 0, bad = 0;
function checkPage(page) {
  const refs = new Set();
  let last = null;
  for (const m of readFileSync(page, 'utf8').matchAll(/`((?:MotorcycleRental\/|README)[^`:]*):(\d+)`|\blines? (\d+)(?:(?:, | and )(\d+))?(?:(?:, | and )(\d+))?(?:(?:, | and )(\d+))?(?:(?:, | and )(\d+))?/g)) {
    if (m[1]) { last = m[1]; refs.add(m[1] + ':' + m[2]); }
    else if (last) for (const n of m.slice(3)) if (n) refs.add(last + ':' + n);
  }
  const before = bad;
  for (const ref of [...refs].sort()) {
    const i = ref.lastIndexOf(':'), path = ref.slice(0, i), line = Number(ref.slice(i + 1));
    if (!existsSync(path)) { console.log('MISSING FILE  ' + page + ': ' + ref); bad++; continue; }
    // The newline that ends a file starts no line.
    const lines = readFileSync(path, 'utf8').replace(/\n$/, '').split('\n');
    if (line < 1 || line > lines.length) { console.log('MISSING LINE  ' + page + ': ' + ref); bad++; continue; }
    console.log(ref + '  |  ' + lines[line - 1].trim().slice(0, 110));
  }
  total += refs.size;
  if (refs.size) console.log('\n' + page + ': ' + refs.size + ' references, ' + (bad - before) + ' broken\n');
}

const given = process.argv.slice(2);
(given.length ? given : set()).forEach(checkPage);
// Nothing read in the whole set means the form of the references changed.
if (!given.length && !total) { console.log('PROBLEM: no reference was read in any page'); bad++; }
console.log('\n' + total + ' references, ' + bad + ' broken');
process.exit(bad ? 1 : 0);
