// The end-to-end test of #38. Run it with "bash MotorcycleRental/end-to-end.sh", which starts a new stack for it.
import { defineConfig } from '@playwright/test';

export default defineConfig({
  testDir: '.',
  workers: 1,
  // A second try would find the driver already signed up, and would hide a failure that comes and goes (D312).
  retries: 0,
  forbidOnly: !!process.env['CI'],
  reporter: 'list',
  outputDir: 'test-results',
  timeout: 180_000,
  expect: { timeout: 20_000 },
  use: {
    baseURL: 'http://localhost:4200',
    actionTimeout: 20_000,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
    locale: 'en-US',
    // the zone of the business
    timezoneId: 'America/Sao_Paulo',
    // The order of the parts of a date field, which "locale" does not change: Windows follows the argument, Linux the variable.
    launchOptions: { args: ['--lang=en-US'], env: { ...process.env, LANGUAGE: 'en-US' } },
  },
});
