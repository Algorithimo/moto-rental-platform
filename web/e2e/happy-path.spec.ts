// The whole path of the application in a real browser, against a new stack (#38). The five steps are the ones of the
// issue; the comments name the cases of docs/ui-test-cases.md that each step goes through.
import { expect, Page, test } from '@playwright/test';
import { randomInt } from 'node:crypto';

const passwords = { admin: process.env['TEST_ADMIN_PASSWORD'], driver: process.env['TEST_DRIVER_PASSWORD'] };
if (!passwords.admin || !passwords.driver) {
  throw new Error('Run "bash MotorcycleRental/end-to-end.sh": it makes the passwords of the test people of its stack');
}

// the data of this run
const digits = (count: number) => Array.from({ length: count }, () => randomInt(10)).join('');
const letters = (count: number) => Array.from({ length: count }, () => String.fromCharCode(65 + randomInt(26))).join('');
const motorcycle = { identifier: `E2E-${digits(6)}`, year: '2024', model: 'Honda CG 160', plate: `${letters(3)}${digits(1)}${letters(1)}${digits(2)}` };

// the second test needs the motorcycle of the first
test.describe.configure({ mode: 'serial' });

async function signIn(page: Page, person: 'admin' | 'driver') {
  await page.goto('/');
  await page.getByRole('button', { name: 'Sign in' }).click(); // UT-001
  // the page of the provider (UT-002)
  await page.locator('#username').fill(`${person}@example.test`);
  await page.locator('#password').fill(passwords[person]!);
  await page.locator('#password').press('Enter');
}

const menu = (page: Page) => page.getByRole('navigation', { name: 'Main' });

test('the administrator registers a motorcycle and sees its notification', async ({ page }) => {
  await test.step('1. the administrator registers a motorcycle', async () => {
    await signIn(page, 'admin');
    await expect(page.getByRole('heading', { name: 'Motorcycles', level: 1 })).toBeVisible();
    await expect(menu(page).getByRole('link')).toHaveText(['Motorcycles', 'Notifications']);
    await expect(page.getByText('No motorcycle registered yet')).toBeVisible();

    await page.getByRole('link', { name: 'Register a motorcycle' }).click(); // UT-017
    await page.getByLabel('Identifier').fill(motorcycle.identifier);
    await page.getByLabel('Year').fill(motorcycle.year);
    await page.getByLabel('Model').fill(motorcycle.model);
    await page.getByLabel('Plate').fill(motorcycle.plate);
    await page.getByRole('button', { name: 'Register', exact: true }).click();

    // UT-016 and UT-010
    await expect(page.getByRole('status')).toContainText(`Motorcycle ${motorcycle.plate} registered`);
    const row = page.getByRole('row').filter({ hasText: motorcycle.plate });
    await expect(row).toHaveClass(/\bnew\b/);
    await expect(row.getByRole('cell')).toHaveText([motorcycle.plate, motorcycle.identifier, motorcycle.year, motorcycle.model]);
    await expect(page.getByText('Page 1 of 1, 1 motorcycle')).toBeVisible();
  });

  await test.step('2. the administrator sees its notification', async () => {
    await page.getByRole('link', { name: 'See the notifications' }).click();
    // UT-023: the worker stores it some seconds after the registration, and the link of the open screen reads nothing again
    const row = page.getByRole('row').filter({ hasText: motorcycle.plate });
    await expect(async () => {
      await menu(page).getByRole('link', { name: 'Motorcycles' }).click();
      await menu(page).getByRole('link', { name: 'Notifications' }).click();
      await expect(row).toBeVisible({ timeout: 3_000 });
    }).toPass({ timeout: 60_000, intervals: [1_000, 5_000] });
    await expect(row.getByRole('cell').nth(2)).toHaveText(motorcycle.identifier);
    await expect(row.getByRole('cell').nth(3)).toHaveText(motorcycle.model);
    await expect(row.getByRole('cell').nth(4)).toHaveText(motorcycle.year);
  });
});
