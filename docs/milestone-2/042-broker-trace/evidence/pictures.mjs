// The trace of #42 in the dashboard of the disposable copy that stack.sh starts: signs in, opens it, tells its lines and takes a picture.
//   node --env-file=<folder of the copy>/MotorcycleRental/.env pictures.mjs <trace> <file.png>
// The token is the one made at random for that copy. It is typed in the page, and printed nowhere.
import { check, openBrowser, until } from '../../../tools/local-browser.mjs';

const [trace, file] = process.argv.slice(2);
const dashboard = 'http://localhost:48888';
const browser = await openBrowser();
let error;
try {
  const tab = await browser.Tab.open(await browser.person());
  await tab.send('Emulation.setDeviceMetricsOverride', { width: 1500, height: 800, deviceScaleFactor: 1.5, mobile: false });
  const click = async (element) => {
    const at = await tab.run(`(() => { const r = (${element}).getBoundingClientRect(); return { x: r.x + r.width / 2, y: r.y + r.height / 2 }; })()`);
    for (const type of ['mousePressed', 'mouseReleased']) await tab.send('Input.dispatchMouseEvent', { type, ...at, button: 'left', clickCount: 1 });
  };
  await tab.go(`${dashboard}/login`);
  const ready = () => tab.run('(() => { const field = document.querySelector("#token-text-field"); if (!field) return false; field.focus(); return true; })()');
  await until('the page that asks the token', ready);
  await new Promise((done) => { setTimeout(done, 2000); }); // the page is of Blazor: before it connects, what is typed is lost
  await ready();
  await tab.send('Input.insertText', { text: process.env.TELEMETRY_DASHBOARD_TOKEN });
  await click('document.querySelector("fluent-button[type=submit]")');
  await until('the sign-in', async () => !(await tab.url()).includes('/login'));
  await tab.go(`${dashboard}/traces/detail/${trace}`);
  await tab.shows('process MotorcycleCreatedEvent', 30);
  await new Promise((done) => { setTimeout(done, 2000); });
  console.log((await tab.run('document.body.innerText')).split('\n').map((line) => line.trim()).filter(Boolean).join('\n'));
  // the last command of the trace, with its text
  const rows = '[...document.querySelectorAll("*")].filter((e) => [...e.childNodes].some((n) => n.nodeType === 3 && n.textContent.trim() === "postgresql"))';
  await click(`${rows}.at(-1)`);
  await tab.shows('db.query.text', 15);
  const told = await tab.run('document.body.innerText + [...document.querySelectorAll("[title], input")].map((e) => e.title + e.value).join(" ")');
  check('the last command stores the notification', /INSERT INTO "MotorcycleEvents"/.test(told), /db\.query\.text[^]{0,120}/.exec(told)?.[0]);
  await new Promise((done) => { setTimeout(done, 1000); });
  await tab.savePicture(file);
} catch (e) { error = e; }
process.exitCode = await browser.close(error);
