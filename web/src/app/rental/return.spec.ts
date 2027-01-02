import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { ACTIVE } from '../api/testing';
import { ok, openedAt } from '../motorcycles/testing';
import { openedAsDriver } from '../registration/testing';
import { EARLY, LATE, NO_PENALTY, ON_DAY, START_DAY } from './testing';

const RENTAL_URL = `http://api.test/api/rentals/${ACTIVE.id}`;
const ADDRESS = `/rentals/${ACTIVE.id}/return`;

type Screen = Awaited<ReturnType<typeof openedAsDriver>>;

const problem = (status: number, detail: string) => ({ title: 'Refused', status, detail });
const FAILED = 'An error occurred while processing your request';

const url = () => TestBed.inject(Router).url;
const alert = (screen: Screen) => screen.said('[role="alert"] p');
const status = (screen: Screen) => screen.said('[role="status"]');
const actions = (screen: Screen) => screen.said('.actions > *');
const facts = (screen: Screen) => screen.said('.facts > div');

function answerRead(screen: Screen, rental: object = ACTIVE) {
  screen.http.expectOne(RENTAL_URL).flush(ok(rental));
  screen.harness.detectChanges();
}

/** Only the clock is moved: the day of the browser is what fills the date (D299). */
function today(day: number) {
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(new Date(2030, 5, day, 12));
}

const dateField = (screen: Screen) => screen.input('Return date');

async function opened(rental: object = ACTIVE, day = 14) {
  today(day);
  const screen = await openedAsDriver(ADDRESS);
  answerRead(screen, rental);
  return screen;
}

afterEach(() => vi.useRealTimers());

const SIMULATE = `${RENTAL_URL}/simulate-return`;

/** Presses and draws, without waiting: also with the clock of a test. */
function tap(screen: Screen, name: string) {
  screen.button(name).click();
  screen.harness.detectChanges();
}

/** Writes in the date field, as a person who types. */
function type(screen: Screen, date: string) {
  const field = dateField(screen);
  field.value = date;
  field.dispatchEvent(new Event('input'));
  screen.harness.detectChanges();
}

const simulation = (screen: Screen) => screen.http.expectOne(SIMULATE);

function answerAmount(screen: Screen, body: object = EARLY) {
  simulation(screen).flush(ok(body));
  screen.harness.detectChanges();
}

/** The amount of this day is on the screen. */
async function amount(body: object = EARLY, rental: object = ACTIVE) {
  const screen = await opened(rental);
  type(screen, (body as typeof EARLY).returnDate.slice(0, 10));
  tap(screen, 'See the amount');
  answerAmount(screen, body);
  return screen;
}

describe('return, the screen and its read', () => {
  it('asks for the role of the driver', async () => {
    const screen = await openedAt(ADDRESS);

    expect(url()).toBe('/signin/forbidden');
    screen.http.expectNone(RENTAL_URL);
  });

  it('says that the rental is being loaded', async () => {
    const screen = await openedAsDriver(ADDRESS);

    expect(screen.said('h1')).toEqual(['Return the motorcycle']);
    expect(status(screen)).toEqual(['Loading the rental']);
    screen.http.expectOne(RENTAL_URL);
  });

  it.each([404, 400])('says that the rental was not found after a %i, and leads to the rentals', async (code) => {
    const screen = await openedAsDriver(ADDRESS);

    screen.http.expectOne(RENTAL_URL).flush(problem(code, 'Rental not found'), { status: code, statusText: 'Refused' });
    screen.harness.detectChanges();

    expect(alert(screen)).toEqual(['Rental not found']);
    expect(actions(screen)).toEqual(['See my rentals']);
    expect(screen.link('See my rentals').getAttribute('href')).toBe('/rentals');
  });

  it('shows the sentence of the API after another failure, and reads again', async () => {
    const screen = await openedAsDriver(ADDRESS);

    screen.http.expectOne(RENTAL_URL).flush(problem(500, FAILED), { status: 500, statusText: 'Error' });
    screen.harness.detectChanges();

    expect(alert(screen)).toEqual([FAILED]);
    await screen.press('Try again');
    screen.http.expectOne(RENTAL_URL);
    expect(status(screen)).toEqual(['Loading the rental']);
  });
});

describe('return, the date', () => {
  it('UT-079 shows the rental, a date and the way to see the amount', async () => {
    const screen = await opened();

    expect(screen.said('h1')).toEqual(['Return the motorcycle']);
    expect(screen.said('p.period')).toEqual(['Your rental of 7 days, 11 to 18 June 2030.']);
    expect(dateField(screen).type).toBe('date');
    expect(dateField(screen).value).toBe('2030-06-14');
    expect(actions(screen)).toEqual(['See the amount']);
    expect(screen.said('p.hint')).toEqual([
      'You can return the motorcycle from today up to the expected end or, if that day has passed, only today. For any other day the amount is only an estimate.',
    ]);
    screen.http.expectNone(() => true);
  });

  it.each([
    [10, '2030-06-11'],
    [14, '2030-06-14'],
    [20, '2030-06-20'],
  ])('fills the date, on %i June, with the later of today and the start (D299)', async (day, date) => {
    const screen = await opened(ACTIVE, day);

    expect(dateField(screen).value).toBe(date);
  });
});

describe('return, the amount', () => {
  it('UT-080 says that it is calculating, with the date and the button closed', async () => {
    const screen = await opened();

    tap(screen, 'See the amount');

    expect(status(screen)).toEqual(['Calculating']);
    expect(dateField(screen).disabled).toBe(true);
    expect(screen.button('See the amount').disabled).toBe(true);
    expect(simulation(screen).request.body).toEqual({ returnDate: '2030-06-14' });
  });

  it.each([
    ['UT-081 early', EARLY, ['Return date14 June 2030', 'Days used3', 'Days chargedR$ 90.00', 'PenaltyR$ 24.00', 'Extra daysR$ 0.00', 'Final amountR$ 114.00']],
    ['UT-082 on the expected day', ON_DAY, ['Return date18 June 2030', 'Days used7', 'Days chargedR$ 210.00', 'PenaltyR$ 0.00', 'Extra daysR$ 0.00', 'Final amountR$ 210.00']],
    ['UT-083 late', LATE, ['Return date20 June 2030', 'Days used9', 'Days chargedR$ 210.00', 'PenaltyR$ 0.00', 'Extra daysR$ 100.00', 'Final amountR$ 310.00']],
    ['UT-084 on the first day', START_DAY, ['Return date11 June 2030', 'Days used1', 'Days chargedR$ 30.00', 'PenaltyR$ 36.00', 'Extra daysR$ 0.00', 'Final amountR$ 66.00']],
    ['UT-085 with no penalty', NO_PENALTY, ['Return date21 June 2030', 'Days used10', 'Days chargedR$ 220.00', 'PenaltyR$ 0.00', 'Extra daysR$ 0.00', 'Final amountR$ 220.00']],
  ])('%s: every amount and the sentence are the ones of the API', async (_, body, rows) => {
    const screen = await amount(body);

    expect(screen.said('p.said')).toEqual([body.message]);
    expect(facts(screen)).toEqual(rows);
    expect(actions(screen)).toEqual(['Return this motorcycle']);
    screen.http.expectNone(() => true);
  });
});
