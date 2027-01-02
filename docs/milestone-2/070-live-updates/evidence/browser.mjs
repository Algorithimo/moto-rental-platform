// The checks of #70 in a real browser, with the disposable copy of the local stack (plan, "Checks with the stack", item 3).
//   folder=$(bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh make)
//   node docs/milestone-2/070-live-updates/evidence/browser.mjs "$(cygpath -m "$folder")"
//   bash docs/milestone-2/028-api-authorization/evidence/local-copy.sh remove "$folder"
// No payment simulator is started, so the charge of the return stays "Waiting" until the script writes it.
import { check, until } from '../../../tools/local-browser.mjs';
import { session } from './common.mjs';

const STOPPED = 'Live updates stopped. Reconnecting';
const GONE = 'DEF4G56 was just rented and left the list';

const { browser, Tab, sql, api, register, secondPerson, run, start, ready } = await session(process.argv[2]);

async function checks() {
  start('api', 'worker', 'keycloak', 'web');
  await ready();
  const bikes = {};
  const motorcycle = async (plate) => (bikes[plate] = (await api('admin', 'POST', '/admin/motorcycles', { identifier: plate, year: 2024, model: 'Model A', plate })).id);
  for (const plate of ['ABC1D23', 'DEF4G56', 'XYZ9K87', 'BRA2E19']) await motorcycle(plate);
  await register('driver', '12345678000195', '12345678901');
  await secondPerson();
  await register('second', '11222333000181', '98765432109');
  await until('the four notifications', async () => sql('select count(*) from "MotorcycleEvents"') === '4', 60);

  // a rental returned today that started three days ago: its charge waits
  const made = await api('driver', 'POST', '/rentals', { motorcycleId: bikes.ABC1D23, plan: 'Days7' });
  sql(`update "Rentals" set "StartDate" = "StartDate" - 4, "ExpectedEndDate" = "ExpectedEndDate" - 4 where "Id" = '${made.id}'`);
  await api('driver', 'POST', `/rentals/${made.id}/return`, { returnDate: sql(`select ("StartDate" + 3)::text from "Rentals" where "Id" = '${made.id}'`) });

  const notifications = await Tab.at('admin', '/notifications', 'Newest first');
  const rent = await Tab.at('driver', '/rent', '2. Motorcycle');
  const payment = await Tab.at('driver', `/rentals/${made.id}/payment`, 'Waiting for payment');
  const tabs = [notifications, rent, payment];
  // a load of the page would lose this
  for (const tab of tabs) await tab.run('window.sameLoad = true');
  const plates = () => rent.said('.cards .plate');
  const news = () => rent.said('.message.news p');
  const focused = () => rent.run('document.activeElement.getAttribute("aria-label") ?? document.activeElement.tagName');
  const focus = (plate) => rent.run(`document.querySelector('.cards button[aria-label$="${plate}"]').focus()`);

  console.log('\nUT-024, FT-028. A notification stored with the list open');
  await motorcycle('JKL1234');
  await notifications.shows('1 new notification', 60);
  check('the new one is in the list, with no load of the page', (await notifications.said('tbody .plate')).includes('JKL1234'), await notifications.said('tbody .plate'));

  console.log('\nUT-055, FT-052, FT-115. Rented by another driver, and back when returned');
  await until('JKL1234 in the free list', async () => (await plates()).includes('JKL1234'));
  await rent.run(`document.querySelectorAll('input[name=plan]')[2].click()`);
  await focus('XYZ9K87');
  const other = await api('second', 'POST', '/rentals', { motorcycleId: bikes.DEF4G56, plan: 'Days7' });
  await rent.shows(GONE);
  check('it left, with the sentence and the plan marked', !(await plates()).includes('DEF4G56') && (await rent.run(`document.querySelectorAll('input[name=plan]')[2].checked`)), { plates: await plates(), news: await news() });
  check('the focus stays on the button of a card that stayed', (await focused()) === 'Choose Model A, XYZ9K87', await focused());
  sql(`update "Rentals" set "StartDate" = "StartDate" - 4, "ExpectedEndDate" = "ExpectedEndDate" - 4 where "Id" = '${other.id}'`);
  await api('second', 'POST', `/rentals/${other.id}/return`, { returnDate: sql(`select ("StartDate" + 3)::text from "Rentals" where "Id" = '${other.id}'`) });
  await until('DEF4G56 back', async () => (await plates()).includes('DEF4G56'));
  check('it is back, and the sentence is gone', (await news()).length === 0, await news());

  console.log('\nThe keyboard focus when the card that has it leaves');
  await focus('DEF4G56');
  await api('second', 'POST', '/rentals', { motorcycleId: bikes.DEF4G56, plan: 'Days7' });
  await rent.shows(GONE);
  const left = await focused();
  await rent.key('Tab');
  const next = await focused();
  check('Tab goes on in the list, not from the top of the page', next.startsWith('Choose '), { afterItLeft: left, afterTab: next });

  console.log('\nUT-026, UT-056, UT-101, FT-106, FT-116. The API stops and comes back with the three screens open');
  const kept = await plates();
  run('docker', ['stop', 'i28_api']);
  for (const tab of tabs) await tab.shows(STOPPED, 45);
  check('the lists and the amount stay', JSON.stringify(await plates()) === JSON.stringify(kept) && (await notifications.said('tbody tr')).length === 5 && (await payment.said('p.amount'))[0] === 'R$ 114.00', { plates: await plates(), amount: await payment.said('p.amount') });
  // changed with the API down
  sql(`delete from "Motorcycles" where "Id" = '${bikes.BRA2E19}'`);
  sql(`insert into "MotorcycleEvents" ("Id", "CreatedAt", "UpdatedAt", "EventData", "EventType", "MotorcycleId", "ProcessedAt", "SourceEventId", "Year") values (gen_random_uuid(), now(), now(), '{}', 'MotorcycleRegistered', gen_random_uuid(), now(), gen_random_uuid(), 2024)`);
  sql(`update "Payments" set "Status" = 'Paid' where "RentalId" = '${made.id}'`);
  run('docker', ['start', 'i28_api']);
  await ready();
  await payment.shows('Payment confirmed', 45);
  await notifications.shows('2 new notifications', 45);
  await until('BRA2E19 gone', async () => !(await plates()).includes('BRA2E19'), 45);
  for (const tab of tabs) await until('the sentence to go', async () => !(await tab.text()).includes(STOPPED));
  const same = await Promise.all(tabs.map((tab) => tab.run('window.sameLoad === true')));
  check('the state of now is on the three screens, with no load of the page', same.every(Boolean), same);

  console.log('\nThe console');
  const errors = tabs.flatMap((tab) => tab.errors).filter((text) => !text.includes('kaspersky-labs.com'));
  check('no error of ours in the console', errors.length === 0, errors);
  browser.checkConsole();
}

let stopped;
try { await checks(); } catch (error) { stopped = error; }
process.exit(await browser.close(stopped));
