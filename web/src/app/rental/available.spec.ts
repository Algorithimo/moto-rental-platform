import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { Page, Plan } from '../api/api-client';
import { ok, pageOf } from '../motorcycles/testing';
import { openedAsDriver } from '../registration/testing';
import { Renting } from './renting';
import { AVAILABLE_URL, BIKES, PLANS, PLANS_URL } from './testing';

/** Node runs the tests; no types of it are installed for one line. */
declare const process: { env: Record<string, string | undefined> };

type Screen = Awaited<ReturnType<typeof openedAsDriver>>;

const FIRST = pageOf(BIKES.slice(0, 5), 1, 6);

/** Answers the two reads of the screen, the one of this page among them. */
function answer(screen: Screen, page: Page<unknown> = FIRST, plans: Plan[] = PLANS, asked = page.page) {
  screen.http.expectOne(PLANS_URL).flush(ok(plans));
  screen.http.expectOne(`${AVAILABLE_URL}?page=${asked}`).flush(ok(page));
  screen.harness.detectChanges();
}

/** The screen with the plans and the first page already read. */
async function read() {
  const screen = await openedAsDriver('/rent');
  answer(screen);
  return screen;
}

const cards = (screen: Screen) => screen.said('.cards > li');
const checked = (screen: Screen) => screen.all('input[type="radio"]').map((radio) => (radio as HTMLInputElement).checked);

/** Marks a plan, and lets the screen draw it, as a browser does between two actions of a person. */
async function choosePlan(screen: Screen, index: number) {
  (screen.all('input[type="radio"]')[index] as HTMLInputElement).click();
  await screen.harness.fixture.whenStable();
  screen.harness.detectChanges();
}

describe('rent, the choice', () => {
  it('UT-051 says that the motorcycles and the plans are being loaded', async () => {
    const screen = await openedAsDriver('/rent');

    expect(screen.said('h1')).toEqual(['Choose a plan and a motorcycle']);
    expect(screen.said('[role="status"]')).toEqual(['Loading motorcycles and plans']);
    screen.http.expectOne(PLANS_URL);
    screen.http.expectOne(`${AVAILABLE_URL}?page=1`);
  });

  it('UT-052 shows the day of the start, the five plans with 7 days chosen and the free motorcycles', async () => {
    const screen = await read();

    expect(screen.said('p.starts')).toEqual(['The rental starts tomorrow, 11 June 2030.']);
    expect(screen.said('legend')).toEqual(['1. Plan']);
    expect(screen.said('h2')).toEqual(['2. Motorcycle']);
    expect(screen.said('.plan .days')).toEqual(['7 days', '15 days', '30 days', '45 days', '50 days']);
    expect(screen.said('.plan .sum')).toEqual(['R$ 210.00', 'R$ 420.00', 'R$ 660.00', 'R$ 900.00', 'R$ 900.00']);
    expect(screen.said('.plan .terms > span:first-child')).toEqual([
      'R$ 30.00 a day, R$ 50.00 each extra day',
      'R$ 28.00 a day, R$ 50.00 each extra day',
      'R$ 22.00 a day, R$ 50.00 each extra day',
      'R$ 20.00 a day, R$ 50.00 each extra day',
      'R$ 18.00 a day, R$ 50.00 each extra day',
    ]);
    expect(screen.said('.plan .terms > span:last-child')).toEqual([
      'Early return: 20% of the unused days',
      'Early return: 40% of the unused days',
      'Early return: no penalty',
      'Early return: no penalty',
      'Early return: no penalty',
    ]);
    expect(checked(screen)).toEqual([true, false, false, false, false]);
    expect(screen.said('.cards .plate')).toEqual(['ABC1D23', 'DEF4G56', 'XYZ9K87', 'BRA2E19', 'JKL1234']);
    expect(cards(screen)[0]).toBe('ABC1D23Model A2027 Choose');
    expect(screen.all('.cards button').map((button) => button.getAttribute('aria-label'))[0]).toBe('Choose Model A, ABC1D23');
    expect(screen.said('nav[aria-label="Pages"] p')).toEqual(['Page 1 of 2, 6 motorcycles']);
    expect(screen.said('[role="status"]')).toEqual([]);
  });

  it('keeps the motorcycle and the plan chosen, and goes to the confirmation', async () => {
    const screen = await read();

    await choosePlan(screen, 1);
    await screen.press('Choose');

    expect(TestBed.inject(Renting).choice()).toEqual({ motorcycle: BIKES[0], plan: PLANS[1] });
    expect(TestBed.inject(Router).url).toBe('/rent/confirm');
  });

  it('UT-053 shows the second page and keeps the plan chosen', async () => {
    const screen = await read();
    await choosePlan(screen, 2);

    await screen.press('Next');
    answer(screen, pageOf(BIKES.slice(5), 2, 6));

    expect(screen.said('.cards .plate')).toEqual(['MNO5P67']);
    expect(screen.said('nav[aria-label="Pages"] p')).toEqual(['Page 2 of 2, 6 motorcycles']);
    expect(checked(screen)).toEqual([false, false, true, false, false]);
  });

  it('keeps the plan of a choice when the screen is opened again', async () => {
    const screen = await read();
    await choosePlan(screen, 3);

    await screen.harness.navigateByUrl('/registration');
    await screen.harness.navigateByUrl('/rent');
    answer(screen);

    expect(checked(screen)).toEqual([false, false, false, true, false]);
  });

  it('UT-054 says that no motorcycle is free, keeps the plans and looks again with the plan chosen', async () => {
    const screen = await openedAsDriver('/rent');
    answer(screen, pageOf([], 1, 0));

    expect(screen.said('.nothing p')).toEqual(['No motorcycle is free now']);
    expect(screen.said('.plan .days')).toHaveLength(5);
    expect(screen.all('.cards, nav[aria-label="Pages"]')).toEqual([]);
    await choosePlan(screen, 1);
    await screen.press('Look again');
    expect(screen.said('[role="status"]')).toEqual(['Loading motorcycles and plans']);
    answer(screen);

    expect(screen.said('.cards > li')).toHaveLength(5);
    expect(checked(screen)).toEqual([false, true, false, false, false]);
  });

  it('shows the last page that exists when the one asked for is gone', async () => {
    const screen = await read();

    await screen.press('Next');
    answer(screen, pageOf([], 2, 5));
    answer(screen, pageOf(BIKES.slice(0, 5), 1, 5));

    expect(screen.said('.cards > li')).toHaveLength(5);
    expect(screen.said('nav[aria-label="Pages"] p')).toEqual(['Page 1 of 1, 5 motorcycles']);
  });

  it.each([
    ['the plans', PLANS_URL, `${AVAILABLE_URL}?page=1`],
    ['the motorcycles', `${AVAILABLE_URL}?page=1`, PLANS_URL],
  ])('UT-057 shows the sentence of the API when the read of %s fails, and reads both again', async (_, failing, other) => {
    const screen = await openedAsDriver('/rent');
    const pending = screen.http.expectOne(other);

    screen.http.expectOne(failing).flush({ detail: 'An error occurred while processing your request' }, { status: 500, statusText: 'Error' });
    screen.harness.detectChanges();

    expect(screen.said('[role="alert"] p')).toEqual(['An error occurred while processing your request']);
    expect(pending.cancelled).toBe(true);
    await screen.press('Try again');
    answer(screen);
    expect(screen.said('.cards > li')).toHaveLength(5);
  });

  it('UT-057 says the same sentence when no answer arrived', async () => {
    const screen = await openedAsDriver('/rent');

    screen.http.expectOne(PLANS_URL).error(new ProgressEvent('error'));
    screen.harness.detectChanges();

    expect(screen.said('[role="alert"] p')).toEqual(['An error occurred while processing your request']);
    expect(screen.button('Try again')).toBeDefined();
  });

  it.each(['Pacific/Kiritimati', 'America/Los_Angeles'])('shows the day of the API in a browser in %s', async (zone) => {
    const before = process.env['TZ'];
    process.env['TZ'] = zone;
    try {
      const screen = await read();

      expect(screen.said('p.starts')).toEqual(['The rental starts tomorrow, 11 June 2030.']);
    } finally {
      process.env['TZ'] = before;
    }
  });

  it('cancels its reads when it is left', async () => {
    const screen = await openedAsDriver('/rent');
    const plans = screen.http.expectOne(PLANS_URL);
    const motorcycles = screen.http.expectOne(`${AVAILABLE_URL}?page=1`);

    await screen.harness.navigateByUrl('/registration');

    expect([plans.cancelled, motorcycles.cancelled]).toEqual([true, true]);
  });

  const URL = 'http://api.test/api/rentals';
  const UNSURE = '!We do not know how your last request to rent ended. You may have a rental already. My rentals';

  /** From the list to the confirmation of the first motorcycle, and presses. */
  async function rentTheFirst(screen: Screen) {
    await screen.press('Choose');
    screen.button('Confirm the rental').click();
    screen.harness.detectChanges();
    return screen.http.expectOne(URL);
  }

  it('warns that the end of a request with no answer is not known', async () => {
    const screen = await read();
    expect(screen.said('.unsure')).toEqual([]);
    (await rentTheFirst(screen)).error(new ProgressEvent('error'));

    await screen.harness.navigateByUrl('/rent');
    answer(screen);

    expect(screen.said('.unsure')).toEqual([UNSURE]);
    expect(screen.link('My rentals').getAttribute('href')).toBe('/rentals');
    expect(screen.said('.cards > li')).toHaveLength(5);
  });

  it('warns the same after the screen is left while the request runs, also while it reads', async () => {
    const screen = await read();
    const request = await rentTheFirst(screen);

    await screen.harness.navigateByUrl('/rent');

    expect(request.cancelled).toBe(true);
    expect(screen.said('.unsure')).toEqual([UNSURE]);
    answer(screen);
  });
});
