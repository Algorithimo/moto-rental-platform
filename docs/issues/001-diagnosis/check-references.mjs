// Checks every reference "path:line" of a page (default docs/diagnosis.md; another page as first argument): the file exists and has that line.
// Prints each reference with the line it points to. Exit code 1 if any reference is broken.
import { readFileSync, existsSync } from 'node:fs';
const text = readFileSync(process.argv[2] || 'docs/diagnosis.md', 'utf8');
const refs = new Set();
let last = null;
for (const m of text.matchAll(/`((?:MotorcycleRental\/|README)[^`:]*):(\d+)`|\blines? (\d+)(?:(?:, | and )(\d+))?(?:(?:, | and )(\d+))?(?:(?:, | and )(\d+))?(?:(?:, | and )(\d+))?/g)) {
  if (m[1]) { last = m[1]; refs.add(m[1] + ':' + m[2]); }
  else if (last) for (const n of m.slice(3)) if (n) refs.add(last + ':' + n);
}
let bad = 0;
for (const ref of [...refs].sort()) {
  const i = ref.lastIndexOf(':'), path = ref.slice(0, i), line = Number(ref.slice(i + 1));
  if (!existsSync(path)) { console.log('MISSING FILE  ' + ref); bad++; continue; }
  // The newline that ends a file starts no line.
  const lines = readFileSync(path, 'utf8').replace(/\n$/, '').split('\n');
  if (line < 1 || line > lines.length) { console.log('MISSING LINE  ' + ref); bad++; continue; }
  console.log(ref + '  |  ' + lines[line - 1].trim().slice(0, 110));
}
console.log('\n' + refs.size + ' references, ' + bad + ' broken');
process.exit(bad ? 1 : 0);
