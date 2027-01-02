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

const STOPPED = 'Live updates stopped. Reconnecting';
const PAGE_1 = `${AVAILABLE_URL}?page=1`;
const PAGE_2 = `${AVAILABLE_URL}?page=2`;
const [ABC, DEF, XYZ, BRA, JKL, MNO] = BIKES;
const bike = (plate: string) => ({ ...ABC, id: plate, plate });

const news = (screen: Screen) => screen.said('.message.news[role="status"] p');
const bad = (screen: Screen) => screen.said('.message.bad[role="alert"] p');
const plates = (screen: Screen) => screen.said('.cards .plate');
const position = (screen: Screen) => screen.said('nav[aria-label="Pages"] p');

/** The screen with its first read answered, opened from another one with the clock of the test. */
async function watching(page: Page<unknown> = FIRST) {
  const screen = await openedAsDriver('/nowhere');
  vi.useFakeTimers();
  await screen.harness.navigateByUrl('/rent');
  answer(screen, page);
  return screen;
}

function pass(screen: Screen, milliseconds: number) {
  vi.advanceTimersByTime(milliseconds);
  screen.harness.detectChanges();
}

/** The question that leaves 5 seconds after the last answer, and not before. */
function question(screen: Screen, url = PAGE_1) {
  pass(screen, 4999);
  screen.http.expectNone(url);
  pass(screen, 1);
  return screen.http.expectOne(url);
}

function brings(screen: Screen, page: Page<unknown>) {
  question(screen, `${AVAILABLE_URL}?page=${page.page}`).flush(ok(page));
  screen.harness.detectChanges();
}

/** Presses and draws, without waiting: the clock is the one of the test. */
function tap(screen: Screen, name: string) {
  screen.button(name).click();
  screen.harness.detectChanges();
}

function asksNoMore(screen: Screen) {
  pass(screen, 120_000);
  screen.http.expectNone(() => true);
}

describe('rent, the list that is asked again', () => {
  afterEach(() => vi.useRealTimers());

  it('asks each 5 seconds for the page of motorcycles shown, and not for the plans', async () => {
    const screen = await watching();

    const request = question(screen);
    screen.http.expectNone(PLANS_URL);
    expect(screen.said('.message')).toEqual([]);
    request.flush(ok(FIRST));
    screen.harness.detectChanges();

    expect(screen.said('.message')).toEqual([]);
    expect(plates(screen)).toEqual(['ABC1D23', 'DEF4G56', 'XYZ9K87', 'BRA2E19', 'JKL1234']);
    question(screen);
    screen.http.expectNone(PLANS_URL);
  });

  it('UT-055 takes the rented one away and says it, with the plan kept, until it is back', async () => {
    const screen = await watching();
    (screen.all('input[type="radio"]')[2] as HTMLInputElement).click();
    screen.harness.detectChanges();
    const first = screen.all('.cards > li')[0];
    const rented = pageOf([ABC, XYZ, BRA, JKL, MNO], 1, 5);

    brings(screen, rented);

    expect(news(screen)).toEqual(['DEF4G56 was just rented and left the list']);
    expect(screen.said('.message.news .mark')).toEqual(['i']);
    expect(screen.all('p.starts + .message.news + fieldset')).toHaveLength(1);
    expect(plates(screen)).toEqual(['ABC1D23', 'XYZ9K87', 'BRA2E19', 'JKL1234', 'MNO5P67']);
    expect(position(screen)).toEqual(['Page 1 of 1, 5 motorcycles']);
    expect(checked(screen)).toEqual([false, false, true, false, false]);
    expect(screen.all('.cards > li')[0]).toBe(first);

    brings(screen, rented);
    expect(news(screen)).toEqual(['DEF4G56 was just rented and left the list']);

    brings(screen, FIRST);
    expect(news(screen)).toEqual([]);
    expect(plates(screen)).toEqual(['ABC1D23', 'DEF4G56', 'XYZ9K87', 'BRA2E19', 'JKL1234']);
    expect(checked(screen)).toEqual([false, false, true, false, false]);
  });

  it('says two at once, writes the sentence again for another page, and takes it away', async () => {
    const screen = await watching(pageOf([ABC, DEF, XYZ, BRA, JKL], 1, 8));

    brings(screen, pageOf([ABC, BRA, JKL, MNO, bike('AAA1A11')], 1, 6));
    expect(news(screen)).toEqual(['DEF4G56 and XYZ9K87 were just rented and left the list']);

    brings(screen, pageOf([ABC, JKL, MNO, bike('AAA1A11'), bike('BBB2B22')], 1, 6));
    expect(news(screen)).toEqual(['BRA2E19 was just rented and left the list']);

    // one comes in before: the last goes to the page after, and nothing surely left
    brings(screen, pageOf([bike('CCC3C33'), ABC, JKL, MNO, bike('AAA1A11')], 1, 7));
    expect(news(screen)).toEqual([]);
  });

  it('says three at once, and a read of the person takes it away', async () => {
    const screen = await watching(pageOf([ABC, DEF, XYZ, BRA, JKL], 1, 9));
    brings(screen, pageOf([ABC, JKL, MNO, bike('AAA1A11'), bike('BBB2B22')], 1, 6));
    expect(news(screen)).toEqual(['DEF4G56, XYZ9K87 and BRA2E19 were just rented and left the list']);

    tap(screen, 'Next');
    answer(screen, pageOf([bike('CCC3C33')], 2, 6));

    expect(news(screen)).toEqual([]);
  });

  it('says that the last one of the last page left', async () => {
    const screen = await watching();

    brings(screen, pageOf([ABC, DEF, XYZ, BRA, MNO], 1, 5));

    expect(news(screen)).toEqual(['JKL1234 was just rented and left the list']);
  });

  it('does not say that one was rented when it only moved to the page after', async () => {
    const screen = await watching();

    brings(screen, pageOf([bike('AAA1A11'), ABC, DEF, XYZ, BRA], 1, 7));

    expect(plates(screen)).toEqual(['AAA1A11', 'ABC1D23', 'DEF4G56', 'XYZ9K87', 'BRA2E19']);
    expect(news(screen)).toEqual([]);
  });

  it('does not say it of the first one of a later page that moved to the page before', async () => {
    const [p6, p7, p8, p9, p10, p11, p12] = ['PPP0006', 'PPP0007', 'PPP0008', 'PPP0009', 'PPP0010', 'PPP0011', 'PPP0012'].map(bike);
    const screen = await watching(pageOf([ABC, DEF, XYZ, BRA, JKL], 1, 12));
    tap(screen, 'Next');
    answer(screen, pageOf([p6, p7, p8, p9, p10], 2, 12));

    brings(screen, pageOf([p7, p8, p9, p10, p11], 2, 11));
    expect(plates(screen)).toEqual(['PPP0007', 'PPP0008', 'PPP0009', 'PPP0010', 'PPP0011']);
    expect(news(screen)).toEqual([]);

    // one that stayed is before it: this one surely left
    brings(screen, pageOf([p7, p9, p10, p11, p12], 2, 11));
    expect(news(screen)).toEqual(['PPP0008 was just rented and left the list']);
  });

  it('shows the last page that exists when a question finds the one shown gone', async () => {
    const screen = await watching();
    tap(screen, 'Next');
    answer(screen, pageOf([MNO], 2, 6));

    brings(screen, pageOf([], 2, 5));
    screen.http.expectOne(PAGE_1).flush(ok(pageOf([ABC, DEF, XYZ, BRA, JKL], 1, 5)));
    // as today, a read of another page may bring the plans again
    screen.http.match(PLANS_URL).forEach((request) => request.flush(ok(PLANS)));
    screen.harness.detectChanges();

    expect(position(screen)).toEqual(['Page 1 of 1, 5 motorcycles']);
    expect(plates(screen)).toHaveLength(5);
    question(screen);
  });

  it('keeps the list when the read of the last page fails, and the next question shows that page', async () => {
    const screen = await watching();
    tap(screen, 'Next');
    answer(screen, pageOf([MNO], 2, 6));

    brings(screen, pageOf([], 2, 5));
    screen.http.expectOne(PAGE_1).error(new ProgressEvent('error'));
    // a read of another page may bring the plans again; they end with the page that failed, or alone
    screen.http.match(PLANS_URL).filter((request) => !request.cancelled).forEach((request) => request.flush(ok(PLANS)));
    screen.harness.detectChanges();

    expect(plates(screen)).toEqual(['MNO5P67']);
    expect(bad(screen)).toEqual([STOPPED]);

    pass(screen, 4999);
    screen.http.expectNone(() => true);
    pass(screen, 1);
    // the question may be of the page that is gone, and then the last one is read
    const [gone] = screen.http.match(PAGE_2);
    gone?.flush(ok(pageOf([], 2, 5)));
    screen.http.expectOne(PAGE_1).flush(ok(pageOf([ABC, DEF, XYZ, BRA, JKL], 1, 5)));
    screen.http.match(PLANS_URL).forEach((request) => request.flush(ok(PLANS)));
    screen.harness.detectChanges();

    expect(bad(screen)).toEqual([]);
    expect(position(screen)).toEqual(['Page 1 of 1, 5 motorcycles']);
    expect(plates(screen)).toEqual(['ABC1D23', 'DEF4G56', 'XYZ9K87', 'BRA2E19', 'JKL1234']);
    question(screen);
  });

  it('says that none is free when the last one is rented, and shows the one that is free again', async () => {
    const screen = await watching(pageOf([ABC], 1, 1));

    brings(screen, pageOf([], 1, 0));
    expect(screen.said('.nothing p')).toEqual(['No motorcycle is free now']);
    expect(screen.all('.cards')).toEqual([]);

    brings(screen, pageOf([ABC], 1, 1));
    expect(screen.all('.nothing')).toEqual([]);
    expect(plates(screen)).toEqual(['ABC1D23']);
  });

  it('UT-056 keeps the list and says that the updates stopped, until a question is answered with the list of now', async () => {
    const screen = await watching();

    question(screen).error(new ProgressEvent('error'));
    screen.harness.detectChanges();
    expect(bad(screen)).toEqual([STOPPED]);
    expect(screen.all('p.starts + .message.bad + fieldset')).toHaveLength(1);
    expect(plates(screen)).toHaveLength(5);

    question(screen).flush({ detail: 'An error occurred while processing your request' }, { status: 500, statusText: 'Error' });
    screen.harness.detectChanges();
    expect(bad(screen)).toEqual([STOPPED]);
    expect(plates(screen)).toHaveLength(5);

    brings(screen, pageOf([ABC, XYZ, BRA, JKL, MNO], 1, 5));
    expect(bad(screen)).toEqual([]);
    expect(plates(screen)).toEqual(['ABC1D23', 'XYZ9K87', 'BRA2E19', 'JKL1234', 'MNO5P67']);
    expect(news(screen)).toEqual(['DEF4G56 was just rented and left the list']);
  });

  it('cancels the question under way when the page is turned, and asks then for the new one', async () => {
    const screen = await watching();
    const request = question(screen);

    tap(screen, 'Next');

    expect(request.cancelled).toBe(true);
    answer(screen, pageOf([MNO], 2, 6));
    question(screen, PAGE_2);
    screen.http.expectNone(PAGE_1);
  });

  it('asks no more when it is left between two questions', async () => {
    const screen = await watching();
    brings(screen, FIRST);

    await screen.harness.navigateByUrl('/nowhere');

    asksNoMore(screen);
  });

  it('cancels the question under way when it is left', async () => {
    const screen = await watching();
    const request = question(screen);

    await screen.harness.navigateByUrl('/nowhere');

    expect(request.cancelled).toBe(true);
    asksNoMore(screen);
  });

  it('asks nothing after a failed first read before "Try again"', async () => {
    const screen = await openedAsDriver('/nowhere');
    vi.useFakeTimers();
    await screen.harness.navigateByUrl('/rent');
    screen.http.expectOne(PAGE_1);
    screen.http.expectOne(PLANS_URL).flush({ detail: 'An error occurred while processing your request' }, { status: 500, statusText: 'Error' });
    screen.harness.detectChanges();

    asksNoMore(screen);
    tap(screen, 'Try again');
    answer(screen);

    question(screen);
  });
});
