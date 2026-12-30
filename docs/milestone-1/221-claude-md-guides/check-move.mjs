// Proves that the split of CLAUDE.md lost, repeated and reworded nothing.
// Run from the repository root: node docs/milestone-1/221-claude-md-guides/check-move.mjs [commit before the split]
import { execFileSync } from 'node:child_process';
import { existsSync, readFileSync, statSync } from 'node:fs';
import { dirname, join } from 'node:path';

const before = process.argv[2] ?? 'e704cfe';
const pages = ['CLAUDE.md', 'docs/guide/cloud.md', 'docs/guide/testing.md', 'docs/guide/pages.md'];
const sections = ['Commands', 'Patterns', 'Known hurdles'];
const limit = 32 * 1024;
const links = /\]\(([^)#\s]+)[^)]*\)/g;
let problems = 0;
const problem = (text) => { problems++; console.log(`PROBLEM ${text}`); };

// The rows and items of one section; a link is written from the root of the repository, wherever the page is.
function items(text, section, folder) {
  const part = text.split(/^## /m).find((p) => p.startsWith(`${section}\n`)) ?? '';
  return part.split('\n')
    .filter((line) => /^- /.test(line) || (/^\| /.test(line) && !/^\| ?---|^\| (Purpose|Hurdle) \|/.test(line)))
    .map((line) => line.replace(links, (all, target) =>
      /^https?:/.test(target) ? all : all.replace(target, join(folder, target).replaceAll('\\', '/'))));
}

const old = execFileSync('git', ['show', `${before}:CLAUDE.md`], { encoding: 'utf8' });
const now = pages.map((page) => ({ page, text: readFileSync(page, 'utf8') }));

for (const section of sections) {
  const wanted = items(old, section, '.');
  const found = now.map(({ page, text }) => items(text, section, dirname(page)));
  const all = found.flat();
  for (const item of wanted) {
    const times = all.filter((other) => other === item).length;
    if (times !== 1) problem(`${section}: ${times} times: ${item.slice(0, 90)}`);
  }
  for (const item of all) if (!wanted.includes(item)) problem(`${section}: new or reworded: ${item.slice(0, 90)}`);
  console.log(`${section}: ${wanted.length} before; ${found.map((f, i) => `${pages[i]} ${f.length}`).join(', ')}`);
}

for (const { page, text } of now) {
  const targets = [...text.matchAll(links)].map((m) => m[1]).filter((t) => !/^https?:/.test(t));
  for (const target of targets) if (!existsSync(join(dirname(page), target))) problem(`${page}: no file at ${target}`);
  console.log(`${page}: ${statSync(page).size} bytes, ${targets.length} relative links`);
}

if (statSync('CLAUDE.md').size > limit) problem(`CLAUDE.md is above ${limit} bytes`);
console.log(`${problems} problems`);
process.exitCode = problems ? 1 : 0;
