// Opens the page of Swagger in an installed Edge and records violations of the policy. No password is printed.
import { createRequire } from 'node:module';
import { writeFileSync } from 'node:fs';
const require = createRequire(process.env.LOCALAPPDATA + '/npm-cache/_npx/9833c18b2d85bc59/node_modules/');
const { chromium } = require('playwright');
const [base, out, mode] = process.argv.slice(2);
const log = [];
const say = line => { log.push(line); console.log(line); };
const bare = u => u.split(/[?#]/)[0];
const violations = [];
const browser = await chromium.launch({ channel: 'msedge' });
try {
  const context = await browser.newContext({ viewport: { width: 1280, height: 900 } });
  await context.exposeFunction('__violation', v => violations.push(v));
  await context.addInitScript(() => document.addEventListener('securitypolicyviolation', e =>
    window.__violation(`${e.violatedDirective} blocked ${e.blockedURI} on ${location.origin}${location.pathname}`)));
  context.on('page', p => {
    p.on('console', m => say(`console[${m.type()}] ${bare(p.url())}: ${m.text()}`));
    p.on('pageerror', e => say(`pageerror ${bare(p.url())}: ${e.message}`));
  });
  context.on('response', r => {
    const u = bare(r.url());
    if (u.includes('/api/') || u.includes('openid-connect') || u.includes('/swagger/')) say(`response ${r.status()} ${r.request().method()} ${u}`);
  });
  const page = await context.newPage();
  await page.goto(base + '/swagger/index.html');
  await page.locator('.opblock').first().waitFor();
  say(`rendered: ${await page.locator('.opblock').count()} operations, title "${await page.locator('h1.title, h2.title').first().innerText()}"`.replace(/\n/g, ' '));
  await page.screenshot({ path: `${out}/${mode}-page.png` });

  const call = async (path) => {
    const op = page.locator('.opblock-get').filter({ has: page.locator(`.opblock-summary-path[data-path="${path}"]`) });
    await op.locator('.opblock-summary-control').click();
    await op.locator('button.try-out__btn').click();
    await op.locator('button.execute').click();
    const status = await op.locator('.live-responses-table tbody .response-col_status').first().innerText();
    say(`"Try it out" of GET ${path} on the page answered ${status.trim()}`);
    await op.locator('.live-responses-table').scrollIntoViewIfNeeded();
    // the page writes the token in its curl line: hidden in the image
    await page.screenshot({ path: `${out}/${mode}-call.png`, mask: [page.locator('.curl-command')] });
  };

  if (mode === 'A') {
    await call('/api/motorcycles/available');
    await page.locator('.scheme-container button.authorize').click();
    await page.locator('.modal-ux').waitFor();
    say('the dialog "Authorize" opened');
    await page.screenshot({ path: `${out}/A-authorize.png` });
  } else {
    await page.locator('.scheme-container button.authorize').click();
    const popup = context.waitForEvent('page');
    await page.getByRole('button', { name: 'Apply given OAuth2 credentials' }).click();
    const signIn = await popup;
    await signIn.locator('#username').fill('admin@example.test');
    await signIn.locator('#password').fill(process.env.TEST_ADMIN_PASSWORD);
    const closed = signIn.waitForEvent('close');
    await signIn.locator('#kc-login').click();
    await closed;
    await page.locator('.modal-ux button', { hasText: 'Logout' }).waitFor();
    say('signed in by the page of Keycloak; the dialog offers "Logout"');
    await page.screenshot({ path: `${out}/B-signed-in.png` });
    await page.locator('.modal-ux button.close-modal').click();
    await call('/api/admin/motorcycles');
  }
  await page.waitForTimeout(1000);
  say(`violations of the policy: ${violations.length}`);
  violations.forEach(v => say('  ' + v));

  // control: the listener does see a violation, so zero above means something
  await page.evaluate(() => document.body.insertAdjacentHTML('beforeend', '<i style="color:red"></i>'));
  await page.waitForTimeout(500);
  say(`control, a style set by markup on purpose after the count: ${violations.length} violation(s): ${violations.at(-1)}`);
} finally {
  writeFileSync(`${out}/${mode}-console.txt`, log.join('\n') + '\n');
  await browser.close();
}
