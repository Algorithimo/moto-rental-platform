// V3: breaks a copy of docs/prototype/ in one place at a time and shows that check-prototype.mjs refuses each copy and
// names what was changed. Each copy is given only to the part of the check that should refuse it (--only), three at the
// same time; the untouched folder is checked whole, alone, at the end. The copies live in a temporary folder, removed
// at the end.
// node docs/milestone-2/087-screen-prototype/evidence/deliberate-breaks.mjs
import { spawn } from 'node:child_process';
import { cpSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const original = resolve(here, '../../../prototype');
const row = (name) => new RegExp(`^\\| \`${name}\` \\|.*\\n`, 'm');

/** The part of the check, name, what is replaced in which files, and what the output must say. */
const breaks = [
  ['index', '(a) a row of the README removed', [['README.md', row('fleet-empty'), '']], 'states: fleet-empty fleet empty is in states.js and not in the README'],
  ['index', '(b) a state removed from states.js', [['states.js', /^state\('fleet-empty'.*\n/m, '']], 'states: fleet-empty fleet empty is in the README and not in states.js'],
  ['states:fleet', '(c) a kind changed', [['states.js', "state('fleet-empty', 'empty'", "state('fleet-empty', 'error'"]], 'states: fleet-empty is error when drawn and empty in the README'],
  ['pages', '(d) a word of a sentence of the API changed in both places', [['states.js', 'Plate already exists', 'Plate already taken'], ['README.md', 'Plate already exists', 'Plate already taken']], 'the API does not say "Plate already taken"'],
  ['states:return', '(e) 114.00 changed to 115.00', [['states.js', /114\.00/g, '115.00']], 'return-early: final is R$ 115.00 and should be R$ 114.00'],
  ['walks:SUC-15', '(f) the button of a walk with no address', [['states.js', "button('Return this motorcycle', 'return-confirm')", "'<button>Return this motorcycle</button>'"]], 'walk SUC-15: nothing leads from return-early to return-confirm'],
  ['pages', '(g) a flow taken from the README', [['README.md', 'SUC-12 E7', 'SUC-12 E6']], 'flows: SUC-12 E7 is in the system use cases and not in the README'],
  ['states:fleet', '(h) a grey text of low contrast', [['style.css', '--soft: #4b5867', '--soft: #9aa5b1']], 'look: fleet-list at 360 px: contrast'],
  ['states:photo', '(i) an image of another address', [['states.js', "good('Photo received')", "good('Photo received') + '<img alt=\"\" src=\"https://example.invalid/x.png\">'"]], 'quiet: a request to https://example.invalid/x.png'],
  ['waits', '(j) the cancelling of the wait removed', [['app.js', 'clearTimeout(timer);', '']], 'wait: who left the loading for new-fields was taken to fleet-registered'],
  ['states:confirm', '(k) a "Not decided" note removed', [['states.js', /, \{ open: \[\['#36'.*?\]\] \}/, '']], 'not decided in confirm-form: #36 is in the README and not in the note'],
  ['states:photo', '(l) a sentence of the screen changed only in the prototype', [['states.js', "good('Photo received')", "good('Photo stored')"]], 'text: photo-done does not show "Photo received"'],
  ['states:signup', '(m) two states that draw the same', [['states.js', "bad('CNH already exists')", "bad('CNPJ already exists')"]], 'the same is drawn in signup-cnh-exists, signup-cnpj-exists'],
  ['pages', '(n) a kind that is missing and not said', [['README.md', /^- No `success`.*\n/m, '']], 'kinds a screen does not have: new success is in the tables and not in the list'],
  ['states:available', '(o) the price of a plan changed', [['states.js', "'R$ 28.00'", "'R$ 27.00'"]], 'the plan of 15 days: day is R$ 27.00 and should be R$ 28.00'],
  ['states:new', '(p) a field with no label', [['states.js', '<label for="${id}">${label}</label>', '<p>${label}</p>']], 'look: new-form at 360 px: a field with no label: identifier'],
  ['states:payment', '(q) a screen wider than a phone', [['style.css', '.amount {', '.amount { width: 25rem;']], 'look: payment-waiting at 360 px: wider than the window'],
  ['keyboard', '(r) the focus not drawn', [['style.css', 'outline: 3px solid var(--plate)', 'outline: 0']], 'keyboard: the focus is not seen in'],
  ['states:fleet', '(s) an error in the console', [['app.js', /draw\(\);\s*$/, "draw();\nconsole.error('broken');\n"]], 'quiet: an error in the console: broken'],
  ['double-click', '(t) a page that a double click does not open', [['index.html', '<script src="app.js">', '<script crossorigin src="app.js">']], 'double click: the page was not drawn'],
  ['waits', '(u) the result does not take the place of the loading', [['app.js', 'then.slice(1), true)', 'then.slice(1))']], 'wait: Back from the result leads to new-loading'],
  ['index', '(v) a state left out of the index', [['states.js', 'one.screen === screen)', "one.screen === screen && one.kind !== 'empty')"]], 'index: fleet-empty is in the README and not in the index'],
  ['index', '(w) an unknown address written in the page', [['app.js', 'name ? UNKNOWN', 'name ? UNKNOWN + name']], 'unknown address: #nope-nope'],
  ['switches', '(x) the option that is chosen not marked', [['states.js', 'aria-pressed="${at === name}"', 'aria-pressed="false"']], 'switch: it does not lead to signup-form-b, marked as chosen'],
  ['pages', '(y) a use case with no walk', [['README.md', /^\| SUC-09 \| `photo-done.*\n/m, '']], 'walks: SUC-09 is in the system use cases and not in the walks'],
  ['waits', '(z) a loading that goes on when opened by its address', [['app.js', /: \[\];\n  coming = null;/, ": name === 'new-loading' ? ['fleet-registered'] : [];\n  coming = null;"]], 'wait: a loading opened by its address went to fleet-registered'],
  ['states:signup', '(aa) a decided point with the other option', [['states.js', "point: 'PA-92', chosen: 'B'", "point: 'PA-92', chosen: 'A'"]], 'decided in signup-form: PA-92, option B is in the README and not in the note'],
  ['states:photo', '(bb) what is planned shown as not decided', [['states.js', '{ planned: [[\'#24\'', '{ open: [[\'#24\'']], 'planned in photo-format: #24 is in the README and not in the note'],
];

const folder = mkdtempSync(join(tmpdir(), 'prototype-breaks-'));
const run = (args) => new Promise((done) => {
  const child = spawn(process.execPath, [join(here, 'check-prototype.mjs'), ...args]);
  let output = '';
  child.stdout.on('data', (data) => { output += data; });
  child.stderr.on('data', (data) => { output += data; });
  child.on('close', (code) => done({ code, output }));
});
const started = Date.now();
const results = [];
let wrong = 0;
try {
  const waiting = breaks.map((one, i) => [...one, i]);
  await Promise.all([1, 2, 3].map(async () => {
    for (let next; (next = waiting.shift());) {
      const [part, name, changes, expected, i] = next;
      const copy = join(folder, String(i));
      cpSync(original, copy, { recursive: true });
      const changed = changes.every(([file, from, to]) => {
        const before = readFileSync(join(copy, file), 'utf8').replace(/\r/g, '');
        const after = before.replace(from, () => to);
        writeFileSync(join(copy, file), after);
        return after !== before;
      });
      results[i] = { part, name, expected, changed, ...await run(['--dir', copy, '--only', part]) };
    }
  }));
  for (const { part, name, expected, changed, code, output } of results) {
    const lines = output.split('\n').filter((line) => line.startsWith('DIFFERENCE'));
    const named = lines.find((line) => line.includes(expected));
    const ended = output.trimEnd().endsWith(` ${lines.length} differences`); // and not an exit 1 because the check itself broke
    const seen = changed && code === 1 && ended && named;
    if (!seen) wrong += 1;
    console.log(`${name}\n  --only ${part}: exit ${code}, ${seen ? 'named' : `NOT NAMED: ${expected}`}, ${lines.length} differences\n  ${named ?? lines.slice(0, 5).join('\n  ')}`);
  }
  const untouched = await run([]);
  if (untouched.code !== 0 || untouched.output.includes('PARTIAL')) wrong += 1;
  console.log(`the untouched folder, whole, after them\n  exit ${untouched.code}, ${untouched.output.trim().split('\n').at(-1)}`);
} finally {
  rmSync(folder, { recursive: true, force: true });
}
console.log(`${breaks.length} breaks, ${wrong} not as expected, ${((Date.now() - started) / 1000).toFixed(0)} seconds`);
process.exit(wrong ? 1 : 0);
