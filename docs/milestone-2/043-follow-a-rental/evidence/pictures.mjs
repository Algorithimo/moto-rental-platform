// The steps of docs/follow-a-rental.md in the dashboard of the disposable copy, as a reader does them: signs in with the
// token, opens the addresses that follow.sh printed, takes the picture, finds the trace of the charge, which has no
// address, and reads the names of the metrics. Run from the repository root, after proof.mjs:
//   node <this file> "$(cygpath -m <folder of the copy>)" <picture.png> <trace>...
// The token is the one proof.mjs made for the copy. It is typed in the page, and printed nowhere.
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { openBrowser, until } from '../../../tools/local-browser.mjs';

const [folder, picture, ...traces] = process.argv.slice(2);
const dashboard = 'http://localhost:48888';
const wait = (ms) => new Promise((done) => { setTimeout(done, ms); });
const browser = await openBrowser();
let error;
try {
  const tab = await browser.Tab.open(await browser.person());
  await tab.send('Emulation.setDeviceMetricsOverride', { width: 1500, height: 750, deviceScaleFactor: 1.5, mobile: false });
  const click = async (element) => {
    const at = await tab.run(`(() => { const r = (${element}).getBoundingClientRect(); return { x: r.x + r.width / 2, y: r.y + r.height / 2 }; })()`);
    for (const type of ['mousePressed', 'mouseReleased']) await tab.send('Input.dispatchMouseEvent', { type, ...at, button: 'left', clickCount: 1 });
  };
  // the text of the page, and of what is inside its web components
  const text = () => tab.run(`(() => { const of = (n) => n.nodeType === 3 ? n.textContent : n.nodeName === 'STYLE' || n.nodeName === 'SCRIPT' ? ''
    : [...(n.shadowRoot?.childNodes ?? []), ...n.childNodes].map(of).join(n.nodeName === 'TR' ? ' ' : '\\n');
    return of(document.body).split('\\n').map((l) => l.trim()).filter(Boolean).join('\\n'); })()`);
  const see = async (path, ms = 3000) => { await tab.go(dashboard + path); await wait(ms); console.log(`\n=== ${path}\n${await text()}`); };

  await tab.go(`${dashboard}/login`);
  const ready = () => tab.run('(() => { const field = document.querySelector("#token-text-field"); if (!field) return false; field.focus(); return true; })()');
  await until('the page that asks the token', ready);
  await wait(2000); // the page is of Blazor: before it connects, what is typed is lost
  await ready();
  await tab.send('Input.insertText', { text: JSON.parse(readFileSync(join(folder, 'run.json'))).dashboardToken });
  await click('document.querySelector("fluent-button[type=submit]")');
  await until('the sign-in', async () => !(await tab.url()).includes('/login'));

  for (const [i, trace] of traces.entries()) {
    await see(`/traces/detail/${trace}`);
    if (i === 1) await tab.savePicture(picture); // the return
  }
  await see('/traces/resource/moto-rental-worker');
  await see('/metrics/resource/moto-rental-api', 5000);
  await see('/metrics/resource/moto-rental-worker', 5000);
} catch (e) { error = e; }
process.exitCode = await browser.close(error);
