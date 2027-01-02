// The whole path of the application in a real browser, against a new stack (#38). The five steps are the ones of the
// issue; the comments name the cases of docs/ui-test-cases.md that each step goes through.
import { expect, Locator, Page, test } from '@playwright/test';
import { randomInt } from 'node:crypto';

const passwords = { admin: process.env['TEST_ADMIN_PASSWORD'], driver: process.env['TEST_DRIVER_PASSWORD'] };
if (!passwords.admin || !passwords.driver) {
  throw new Error('Run "bash MotorcycleRental/end-to-end.sh": it makes the passwords of the test people of its stack');
}

// the data of this run
const digits = (count: number) => Array.from({ length: count }, () => randomInt(10)).join('');
const letters = (count: number) => Array.from({ length: count }, () => String.fromCharCode(65 + randomInt(26))).join('');
const motorcycle = { identifier: `E2E-${digits(6)}`, year: '2024', model: 'Honda CG 160', plate: `${letters(3)}${digits(1)}${letters(1)}${digits(2)}` };
// a company number that starts with "12" cannot have all its digits equal
const driver = { name: 'Maria Souza', cnpj: `12.${digits(3)}.${digits(3)}/${digits(4)}-${digits(2)}`, licence: digits(11) };

/** A real PNG of one pixel, followed by zeros up to 1.2 MB: the size of the case UT-038. */
const photo = Buffer.alloc(Math.round(1.2 * 1024 * 1024));
Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64').copy(photo);

// the second test needs the motorcycle of the first
test.describe.configure({ mode: 'serial' });

async function signIn(page: Page, person: 'admin' | 'driver') {
  await page.goto('/');
  await expect(page.getByText('Sign in to choose a motorcycle, follow your rentals or manage the fleet.')).toBeVisible();
  await page.getByRole('button', { name: 'Sign in' }).click(); // UT-001
  // the page of the provider (UT-002)
  await page.locator('#username').fill(`${person}@example.test`);
  await page.locator('#password').fill(passwords[person]!);
  await page.locator('#password').press('Enter');
}

const menu = (page: Page) => page.getByRole('navigation', { name: 'Main' });

/** The notice that says this. A screen may show another one beside it, as "Loading the motorcycles" under "registered". */
const notice = (page: Page, sentence: string) => page.getByRole('status').filter({ hasText: sentence });

/** What a screen tells beside a name, as "Starts". */
const fact = (page: Page, name: string) => page.locator('dt', { hasText: new RegExp(`^${name}$`) }).locator('+ dd');

const DAY = 24 * 60 * 60 * 1000;
const daysAfter = (date: Date, days: number) => new Date(date.getTime() + days * DAY);
/** As the screens write a day: "3 January 2027". */
const written = (date: Date, timeZone = 'UTC') => new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'long', year: 'numeric', timeZone }).format(date);
/** The day of an instant of this run, in the zone of the browser. */
const today = () => written(new Date(), 'America/Sao_Paulo');

/** Key by key, month, day and year: a date field is never filled, and what it holds after is checked. */
async function typeDate(field: Locator, date: Date) {
  const [year, month, day] = date.toISOString().slice(0, 10).split('-');
  await field.pressSequentially(`${month}${day}${year}`);
  await expect(field).toHaveValue(`${year}-${month}-${day}`);
}

test('the administrator registers a motorcycle and sees its notification', async ({ page }) => {
  const before = today();
  await test.step('1. the administrator registers a motorcycle', async () => {
    await signIn(page, 'admin');
    await expect(page.getByRole('heading', { name: 'Motorcycles', level: 1 })).toBeVisible();
    await expect(menu(page).getByRole('link')).toHaveText(['Motorcycles', 'Notifications']);
    await expect(page.getByText('No motorcycle registered yet')).toBeVisible();

    await page.getByRole('link', { name: 'Register a motorcycle' }).click(); // UT-017
    await expect(page.getByText('ABC1234 or ABC1D23; kept in capitals')).toBeVisible();
    await expect(page.getByRole('link', { name: 'Cancel' })).toBeVisible();
    await page.getByLabel('Identifier').fill(motorcycle.identifier);
    await page.getByLabel('Year').fill(motorcycle.year);
    await page.getByLabel('Model').fill(motorcycle.model);
    await page.getByLabel('Plate').fill(motorcycle.plate);
    await page.getByRole('button', { name: 'Register', exact: true }).click();

    // UT-016 and UT-010
    await expect(notice(page, `Motorcycle ${motorcycle.plate} registered`)).toBeVisible();
    const row = page.getByRole('row').filter({ hasText: motorcycle.plate });
    await expect(row).toHaveClass(/\bnew\b/);
    await expect(row.getByRole('cell')).toHaveText([motorcycle.plate, motorcycle.identifier, motorcycle.year, motorcycle.model]);
    await expect(page.getByText('Page 1 of 1, 1 motorcycle')).toBeVisible();
  });

  await test.step('2. the administrator sees its notification', async () => {
    await page.getByRole('link', { name: 'See the notifications' }).click();
    // UT-023 and UT-024: the worker stores it some seconds after the registration, and the open screen shows it by itself
    const row = page.getByRole('row').filter({ hasText: motorcycle.plate });
    await expect(row).toBeVisible({ timeout: 60_000 });
    // stored at a day of this run: two days when it crosses midnight
    await expect(row.getByRole('cell').nth(0)).toHaveText(new RegExp(`^(${before}|${today()}), \\d{2}:\\d{2}$`));
    await expect(row.getByRole('cell').nth(2)).toHaveText(motorcycle.identifier);
    await expect(row.getByRole('cell').nth(3)).toHaveText(motorcycle.model);
    await expect(row.getByRole('cell').nth(4)).toHaveText(motorcycle.year);
  });
});

test('a new driver signs up, rents and returns', async ({ page }) => {
  await test.step('3. a new driver signs up and sends the photo', async () => {
    await signIn(page, 'driver');
    // UT-029: never registered, so the sign-up opens by itself, with no field "Identifier"
    await expect(page.getByRole('heading', { name: 'Sign up as a driver' })).toBeVisible();
    await expect(page.getByLabel('Identifier')).toHaveCount(0);
    await expect(page.getByText('Only A or AB can rent')).toBeVisible();
    await page.getByLabel('Full name').fill(driver.name);
    await page.getByLabel('Company number (CNPJ)').fill(driver.cnpj);
    await typeDate(page.getByLabel('Birth date'), new Date('1990-05-15'));
    await page.getByLabel('Licence number (CNH)').fill(driver.licence);
    await page.getByLabel('Licence category').selectOption('A');
    await page.getByRole('button', { name: 'Sign up' }).click();

    // UT-037
    await expect(page.getByText('You are registered. Send the photo of your licence: without it you cannot rent')).toBeVisible();
    await expect(page.getByText('PNG, BMP or JPEG, up to 5 MB')).toBeVisible();
    const chooser = page.waitForEvent('filechooser');
    await page.getByRole('button', { name: 'Choose the photo' }).click();
    await (await chooser).setFiles({ name: 'licence.png', mimeType: 'image/png', buffer: photo });
    // UT-038
    await expect(page.getByText('licence.png')).toBeVisible();
    await expect(page.getByText('1.2 MB')).toBeVisible();
    await expect(page.getByRole('button', { name: 'Choose another' })).toBeVisible();
    await page.getByRole('button', { name: 'Send', exact: true }).click();
    // UT-040
    await expect(page.getByText('Photo received')).toBeVisible();
    await expect(page.getByRole('link', { name: 'See my registration' })).toBeVisible();
  });

  await test.step('4. the driver rents it', async () => {
    await page.getByRole('link', { name: 'Choose a motorcycle' }).click();
    // UT-052: the day of the start is the one of the API, read from the screen and not from the clock of the test
    const sentence = page.getByText(/^The rental starts tomorrow, .+\.$/);
    await expect(sentence).toBeVisible();
    const start = new Date(`${(await sentence.innerText()).replace(/^.*tomorrow, |\.\s*$/g, '')} UTC`);
    const end = daysAfter(start, 7);
    await expect(page.getByRole('radio')).toHaveCount(5);
    // each choice is named by its label: the days, the total and the terms
    const plans = [[7, '210'], [15, '420'], [30, '660'], [45, '900'], [50, '900']] as const;
    for (const [index, [days, sum]] of plans.entries()) {
      await expect(page.getByRole('radio').nth(index)).toHaveAccessibleName(new RegExp(`^${days} days\\s*R\\$\\s*${sum}\\.00`));
    }
    await expect(page.getByRole('radio', { name: /^7 days/ })).toBeChecked();
    await expect(page.getByText('Page 1 of 1, 1 motorcycle')).toBeVisible();
    await page.getByRole('button', { name: `Choose ${motorcycle.model}, ${motorcycle.plate}` }).click();

    // UT-058
    await expect(page.getByText(motorcycle.plate)).toBeVisible();
    await expect(fact(page, 'Plan')).toHaveText('7 days');
    await expect(fact(page, 'Starts')).toHaveText(written(start));
    await expect(fact(page, 'Expected end')).toHaveText(written(end));
    await expect(fact(page, 'A day')).toHaveText('R$ 30.00');
    await expect(fact(page, 'Total')).toHaveText('R$ 210.00');
    await expect(page.getByRole('link', { name: 'Change plan or motorcycle' })).toBeVisible();
    await page.getByRole('button', { name: 'Confirm the rental' }).click();

    // UT-060
    await expect(notice(page, `Rented. It starts tomorrow, ${written(start)}`)).toBeVisible();
    await expect(page.getByRole('link', { name: 'See my rentals' })).toBeVisible();
  });

  await test.step('5. the driver returns it and follows the payment', async () => {
    // the start shown by "Rented", which the test of step 4 compared with this one
    const start = new Date(`${await fact(page, 'Starts').innerText()} UTC`);
    const day = daysAfter(start, 3);
    await menu(page).getByRole('link', { name: 'My rentals' }).click();
    // UT-071
    const card = page.getByRole('listitem').filter({ hasText: motorcycle.plate });
    await expect(card.getByText('Active', { exact: true })).toBeVisible();
    await expect(card).toContainText(motorcycle.model);
    await card.getByRole('link', { name: 'Open this rental' }).click();
    // UT-075
    await expect(page.getByText(motorcycle.plate)).toBeVisible();
    await expect(page.getByText(motorcycle.model)).toBeVisible();
    await expect(page.getByText('Active', { exact: true })).toBeVisible();
    await expect(fact(page, 'Plan')).toHaveText('7 days');
    await expect(fact(page, 'Starts')).toHaveText(written(start));
    await expect(fact(page, 'Expected end')).toHaveText(written(daysAfter(start, 7)));
    await expect(fact(page, 'A day')).toHaveText('R$ 30.00');
    await expect(fact(page, 'Total of the plan')).toHaveText('R$ 210.00');
    await page.getByRole('link', { name: 'Return this motorcycle' }).click();

    // UT-079: the field comes filled, and the keys write over each part
    await typeDate(page.getByLabel('Return date'), day);
    await page.getByRole('button', { name: 'See the amount' }).click();
    // UT-081
    await expect(page.getByText('Early return detected. A penalty of R$ 24.00 will be applied.')).toBeVisible();
    await expect(fact(page, 'Return date')).toHaveText(written(day));
    await expect(fact(page, 'Days used')).toHaveText('3');
    await expect(fact(page, 'Days charged')).toHaveText('R$ 90.00');
    await expect(fact(page, 'Penalty')).toHaveText('R$ 24.00');
    await expect(fact(page, 'Extra days')).toHaveText('R$ 0.00');
    await expect(fact(page, 'Final amount')).toHaveText('R$ 114.00');
    await page.getByRole('button', { name: 'Return this motorcycle' }).click();
    // UT-090
    await expect(page.getByText(`Return on ${written(day)} for R$ 114.00? It cannot be undone`)).toBeVisible();
    await expect(page.getByRole('button', { name: 'Go back' })).toBeVisible();
    await page.getByRole('button', { name: 'Confirm the return' }).click();
    // UT-092
    await expect(notice(page, 'Returned. R$ 114.00')).toBeVisible();
    await expect(fact(page, 'Days used')).toHaveText('3');
    await expect(fact(page, 'Final amount')).toHaveText('R$ 114.00');

    // UT-092 and UT-099: the payment opens by itself. From here to "Payment confirmed" nothing is reloaded or opened
    await expect(page.getByRole('heading', { name: 'Payment of the rental', level: 1 })).toBeVisible();
    await expect(notice(page, 'Waiting for payment')).toBeVisible();
    await expect(page.getByText('R$ 114.00', { exact: true })).toBeVisible();
    await expect(page.getByText('Simulated payment: no real money moves')).toBeVisible();
    // UT-100: the simulator confirms some seconds after the charge, and the screen asks again
    await expect(notice(page, 'Payment confirmed')).toBeVisible({ timeout: 60_000 });

    // UT-076: what the return told, in the rental
    await page.getByRole('link', { name: 'See the rental' }).click();
    await expect(notice(page, 'Payment confirmed')).toBeVisible();
    await expect(fact(page, 'Returned')).toHaveText(written(day));
    await expect(fact(page, 'Penalty')).toHaveText('R$ 24.00');
    await expect(fact(page, 'Extra days')).toHaveText('R$ 0.00');
    await expect(fact(page, 'Charged')).toHaveText('R$ 114.00');

    // and the motorcycle is free again
    await menu(page).getByRole('link', { name: 'Rent', exact: true }).click();
    await expect(page.getByRole('button', { name: `Choose ${motorcycle.model}, ${motorcycle.plate}` })).toBeVisible();
  });
});
