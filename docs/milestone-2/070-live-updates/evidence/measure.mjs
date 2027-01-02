// From a change stored to the screen showing it, and the requests of one open screen (#70, plan, "Checks with the stack", item 4).
//   folder=$(bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh make)
//   node docs/milestone-2/070-live-updates/evidence/measure.mjs "$(cygpath -m "$folder")"
//   bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh remove "$folder"
// The three screens are measured at the same time. The changes are written by SQL, with no worker and no payment provider.
// One clock: the script, the browser and the psql that says "stored" are all timed by the clock of this machine.
import os from 'node:os';
import { setTimeout as sleep } from 'node:timers/promises';

import { check, until } from '../../../tools/local-browser.mjs';
import { session } from './common.mjs';

const CHANGES = 35;
const PAYMENT_TABS = 3;

const { browser, Tab, sql, openDatabase, register, start, ready } = await session(process.argv[2]);

const notification = `insert into "MotorcycleEvents" ("Id", "CreatedAt", "UpdatedAt", "EventData", "EventType", "MotorcycleId", "ProcessedAt", "SourceEventId", "Year") values (gen_random_uuid(), now(), now(), '{}', 'MotorcycleRegistered', gen_random_uuid(), now(), gen_random_uuid(), 2024)`;
// only one with no rental: the ones of the payments stay
const removal = `delete from "Motorcycles" where "Id" = (select m."Id" from "Motorcycles" m where not exists (select 1 from "Rentals" r where r."MotorcycleId" = m."Id") order by random() limit 1)`;
const flip = (rental) => `update "Payments" set "Status" = case "Status" when 'Waiting' then 'Refused' else 'Waiting' end where "RentalId" = '${rental}'`;

/** In the page: each new value of what the screen shows, with the time it appeared. */
const watch = (tab, value) => tab.run(`(() => { window.seen = []; const now = ${value}; const note = () => { const v = now(); if (v !== null && v !== window.seen.at(-1)?.[1]) window.seen.push([Date.now(), v]); }; note(); new MutationObserver(note).observe(document.body, { subtree: true, childList: true, characterData: true }); })()`);
const total = `() => { const said = document.querySelector('nav[aria-label="Pages"] p')?.textContent.match(/, (\\d+) /); return said ? Number(said[1]) : null; }`;
const state = `() => document.querySelector('.amount') ? (document.querySelector('.message.bad p')?.textContent.trim() === 'Payment refused' ? 'Refused' : 'Waiting') : null`;

const times = { notifications: [], rent: [], payment: [] };
const writes = [];

/** Changes of a count, at random moments that do not follow the questions: they add up, so none hides another. */
async function counted(database, tab, query, step, into) {
  const first = await tab.run('window.seen.at(-1)[1]');
  const stored = [];
  for (let i = 0; i < CHANGES; i += 1) {
    await sleep(Math.random() * 4000);
    stored.push(await database.write(query));
  }
  await until('the last change on the screen', () => tab.run(`window.seen.at(-1)[1] === ${first + step * CHANGES}`), 30);
  const seen = await tab.run('window.seen');
  stored.forEach((write, i) => {
    writes.push(write.stored - write.sent);
    into.push(seen.find(([, value]) => step * (value - first) > i)[0] - write.stored);
  });
}

/** One state, which goes and comes: the next change waits for the screen, and then up to one interval more. */
async function flipped(database, tab, rental, changes) {
  for (let i = 0; i < changes; i += 1) {
    await sleep(Math.random() * 5000);
    const before = await tab.run('window.seen.length');
    const write = await database.write(flip(rental));
    await until('the payment on the screen', () => tab.run(`window.seen.length > ${before}`));
    writes.push(write.stored - write.sent);
    times.payment.push((await tab.run(`window.seen[${before}][0]`)) - write.stored);
  }
}

async function requestsInAMinute(tabs) {
  const count = (tab) => ({ calls: tab.calls.filter((call) => call.includes(' /api/')).length, preflights: tab.preflights });
  const before = Object.values(tabs).map(count);
  await sleep(60_000);
  Object.entries(tabs).forEach(([name, tab], i) => {
    const now = count(tab);
    const calls = now.calls - before[i].calls;
    check(`${name}: at most 12 requests of the API a minute, one open screen`, calls <= 12, `${calls} in 60 s, and ${now.preflights - before[i].preflights} preflights`);
  });
}

async function measure() {
  start('api', 'keycloak', 'web');
  await ready();
  const driver = await register('driver', '12345678000195', '12345678901');
  sql(`insert into "Motorcycles" ("Id", "CreatedAt", "UpdatedAt", "Identifier", "Model", "Year", "Plate") select gen_random_uuid(), now(), now(), 'MOTO-' || i, 'Model A', 2027, 'TST1A' || lpad(i::text, 2, '0') from generate_series(1, ${CHANGES + 15}) i`);
  sql(notification);
  const rentals = sql(`with made as (insert into "Rentals" ("Id", "CreatedAt", "UpdatedAt", "DriverId", "MotorcycleId", "Plan", "Status", "DailyRate", "TotalAmount", "FinalAmount", "PenaltyAmount", "AdditionalAmount", "StartDate", "ExpectedEndDate", "EndDate", "ReturnDate")
    select gen_random_uuid(), now(), now(), '${driver}', "Id", 'Days7', 'Completed', 30, 210, 114, 24, 0, current_date - 3, current_date + 4, current_date, current_date from "Motorcycles" limit ${PAYMENT_TABS} returning "Id"),
    charged as (insert into "Payments" ("Id", "CreatedAt", "UpdatedAt", "RentalId", "AmountInCents", "Status", "Attempts", "NextAttemptAt") select gen_random_uuid(), now(), now(), "Id", 11400, 'Waiting', 0, now() from made returning "RentalId")
    select "RentalId" from charged`).split('\n').map((id) => id.trim());

  const notifications = await Tab.at('admin', '/notifications', 'Newest first');
  const rent = await Tab.at('driver', '/rent', '2. Motorcycle');
  const payments = [];
  for (const rental of rentals) payments.push(await Tab.at('driver', `/rentals/${rental}/payment`, 'Waiting for payment'));
  await watch(notifications, total);
  await watch(rent, total);
  for (const tab of payments) await watch(tab, state);
  const visible = await Promise.all([notifications, rent, ...payments].map((tab) => tab.run('document.visibilityState')));
  check('every tab is visible to the browser, so no timer of it is slowed', visible.every((v) => v === 'visible'), visible);

  const database = openDatabase();
  const from = Date.now();
  await Promise.all([
    requestsInAMinute({ notifications, 'free motorcycles': rent, payment: payments[0] }),
    counted(database, notifications, notification, 1, times.notifications),
    counted(database, rent, removal, -1, times.rent),
    ...payments.map((tab, i) => flipped(database, tab, rentals[i], Math.ceil(CHANGES / PAYMENT_TABS))),
  ]);
  database.close();

  console.log(`\nMeasured on ${new Date(from).toISOString().slice(0, 10)}, in ${Math.round((Date.now() - from) / 1000)} s`);
  console.log(`command: node docs/milestone-2/070-live-updates/evidence/measure.mjs <folder of the copy>`);
  console.log(`machine: ${os.cpus()[0].model.trim()}, ${os.cpus().length} threads, ${Math.round(os.totalmem() / 2 ** 30)} GB, ${os.version()} ${os.release()}, Node ${process.version}`);
  console.log(`changes by SQL: a notification inserted; a free motorcycle deleted; the payment turned between Waiting and Refused (in ${PAYMENT_TABS} tabs, one rental each; no provider takes part)`);
  console.log(`time: from "stored" (psql answered) to the screen changed (MutationObserver), one clock; a write took at most ${Math.max(...writes)} ms`);
  for (const [name, values] of Object.entries(times)) {
    const sorted = [...values].sort((a, b) => a - b);
    const median = (sorted[Math.floor((sorted.length - 1) / 2)] + sorted[Math.ceil((sorted.length - 1) / 2)]) / 2;
    check(`${name}: 30 changes or more, median near 2.5 s, slowest a little over 5 s`, sorted.length >= 30 && median < 3500 && sorted.at(-1) < 6000, `${sorted.length} changes, median ${Math.round(median)} ms, slowest ${sorted.at(-1)} ms`);
  }
}

let stopped;
try { await measure(); } catch (error) { stopped = error; }
process.exit(await browser.close(stopped));
