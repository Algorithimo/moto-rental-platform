import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { ACTIVE } from '../api/testing';
import { ok, openedAt } from '../motorcycles/testing';
import { openedAsDriver } from '../registration/testing';
import { Renting } from './renting';
import { BIKES, EARLY, LATE, NO_PENALTY, ON_DAY, PLANS, RETURNED, START_DAY } from './testing';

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

  async function shows(body: typeof EARLY, rows: string[]) {
    const screen = await amount(body);

    expect(screen.said('p.said')).toEqual([body.message]);
    expect(facts(screen)).toEqual(rows);
    expect(actions(screen)).toEqual(['Return this motorcycle']);
    screen.http.expectNone(() => true);
  }

  // one plain "it" for each case: the checker of the UI cases finds the number only there
  it('UT-081 shows an early return with every amount and the sentence of the API', () =>
    shows(EARLY, ['Return date14 June 2030', 'Days used3', 'Days chargedR$ 90.00', 'PenaltyR$ 24.00', 'Extra daysR$ 0.00', 'Final amountR$ 114.00']));

  it('UT-082 shows a return on the expected day the same way', () =>
    shows(ON_DAY, ['Return date18 June 2030', 'Days used7', 'Days chargedR$ 210.00', 'PenaltyR$ 0.00', 'Extra daysR$ 0.00', 'Final amountR$ 210.00']));

  it('UT-083 shows a late return the same way', () =>
    shows(LATE, ['Return date20 June 2030', 'Days used9', 'Days chargedR$ 210.00', 'PenaltyR$ 0.00', 'Extra daysR$ 100.00', 'Final amountR$ 310.00']));

  it('UT-084 shows a return on the first day the same way', () =>
    shows(START_DAY, ['Return date11 June 2030', 'Days used1', 'Days chargedR$ 30.00', 'PenaltyR$ 36.00', 'Extra daysR$ 0.00', 'Final amountR$ 66.00']));

  it('UT-085 shows a plan with no penalty the same way', () =>
    shows(NO_PENALTY, ['Return date21 June 2030', 'Days used10', 'Days chargedR$ 220.00', 'PenaltyR$ 0.00', 'Extra daysR$ 0.00', 'Final amountR$ 220.00']));
});

/** The refusals of a date, as the API answered them to the same copy. */
const REQUIRED = { title: 'Bad Request', status: 400, errors: { returnDate: ['Return date is required'] } };
const TOO_FAR = { title: 'Bad Request', status: 400, errors: { returnDate: ['Return date is too far in the future'] } };
const BEFORE_START = problem(409, 'Return date cannot be before the rental start date');
const BEFORE_TODAY = problem(409, "Return date cannot be before today. Send today's date");
const AFTER_END = problem(409, "Return date cannot be after the expected end of the rental. Send a date up to it, or today's date if it has already passed");

interface Problem { status: number }

function refuse(screen: Screen, address: string, body: Problem) {
  const request = screen.http.expectOne(address);
  request.flush(body, { status: body.status, statusText: 'Refused' });
  screen.harness.detectChanges();
  return request.request;
}

describe('return, a simulation that is refused', () => {
  async function refusedFor(date: string, body: Problem, sentence: string) {
    const screen = await opened();
    type(screen, date);
    tap(screen, 'See the amount');

    expect(refuse(screen, SIMULATE, body).body).toEqual(date ? { returnDate: date } : {});

    expect(alert(screen)).toEqual([sentence]);
    expect(dateField(screen).value).toBe(date);
    expect(dateField(screen).getAttribute('aria-invalid')).toBe('true');
    expect(screen.all(`#${dateField(screen).getAttribute('aria-describedby')}`)[0].textContent).toContain(sentence);
    expect(actions(screen)).toEqual(['See the amount']);
    expect(screen.page().textContent).not.toContain('Nothing was stored');
  }

  it('UT-086 says on the field that the date is required', () => refusedFor('', REQUIRED, 'Return date is required'));

  it('UT-087 says that the date is before the start, and keeps it', () => refusedFor('2030-06-10', BEFORE_START, BEFORE_START.detail));

  it('UT-088 says that the date is too far ahead, and keeps it', () => refusedFor('9999-12-31', TOO_FAR, 'Return date is too far in the future'));

  async function failedWith(code: number, sentence: string) {
    const screen = await opened();
    tap(screen, 'See the amount');

    simulation(screen).flush(code ? problem(code, sentence) : null, { status: code, statusText: 'Failed' });
    screen.harness.detectChanges();

    expect(alert(screen)).toEqual([sentence]);
    expect(screen.said('p.stored')).toEqual(['Nothing was stored']);
    expect(actions(screen)).toEqual(['Try again']);
    expect(dateField(screen).getAttribute('aria-invalid')).toBeNull();
    tap(screen, 'Try again');
    answerAmount(screen);
    expect(alert(screen)).toEqual([]);
    expect(screen.said('p.said')).toEqual([EARLY.message]);
  }

  it('UT-089 says after a 500 that nothing was stored, and asks again', () => failedWith(500, FAILED));

  it.each([
    [429, 'Too many requests. Try again in 60 seconds'],
    [0, FAILED],
  ])('says the same after a %i', failedWith);

  it('says that the rental was not found when it is no longer there', async () => {
    const screen = await opened();
    tap(screen, 'See the amount');

    refuse(screen, SIMULATE, problem(404, 'Rental not found'));

    expect(alert(screen)).toEqual(['Rental not found']);
    expect(actions(screen)).toEqual(['See my rentals']);
  });
});

describe('return, a date that changes', () => {
  it('takes the amounts away, so that none is beside another date', async () => {
    const screen = await amount();

    type(screen, '2030-06-20');

    expect(facts(screen)).toEqual([]);
    expect(screen.said('p.said')).toEqual([]);
    expect(actions(screen)).toEqual(['See the amount']);
    screen.http.expectNone(() => true);
  });

  it('takes a refusal away too', async () => {
    const screen = await opened();
    tap(screen, 'See the amount');
    refuse(screen, SIMULATE, REQUIRED);

    type(screen, '2030-06-20');

    expect(alert(screen)).toEqual([]);
    expect(dateField(screen).getAttribute('aria-invalid')).toBeNull();
  });
});

const RETURN = `${RENTAL_URL}/return`;
const QUESTION = 'Return on 14 June 2030 for R$ 114.00? It cannot be undone';
const CLOSING = ['Return date14 June 2030', 'Days used3', 'Final amountR$ 114.00'];
const DONE = '✓Returned. R$ 114.00. The charge was asked for';
const PAYMENT = `/rentals/${ACTIVE.id}/payment`;

/** The amount of 14 June is on the screen, and the return of it is asked: the screen is the confirmation. */
async function confirming() {
  const screen = await amount();
  tap(screen, 'Return this motorcycle');
  return screen;
}

describe('return, the confirmation', () => {
  it('UT-090 asks to confirm the date and the final amount, and sends nothing', async () => {
    const screen = await confirming();

    expect(screen.said('h1')).toEqual(['Confirm the return']);
    expect(screen.said('p.question')).toEqual([QUESTION]);
    expect(facts(screen)).toEqual(CLOSING);
    expect(actions(screen)).toEqual(['Confirm the return', 'Go back']);
    screen.http.expectNone(() => true);
  });

  it('UT-090 goes back to the same amount, with no new request', async () => {
    const screen = await confirming();

    tap(screen, 'Go back');

    expect(screen.said('h1')).toEqual(['Return the motorcycle']);
    expect(screen.said('p.said')).toEqual([EARLY.message]);
    expect(dateField(screen).value).toBe('2030-06-14');
    expect(actions(screen)).toEqual(['Return this motorcycle']);
    screen.http.expectNone(() => true);
  });
});

const sent = (screen: Screen) => screen.http.expectOne(RETURN);
const keyOf = (request: ReturnType<typeof sent>) => request.request.headers.get('Idempotency-Key')!;

/** Answers the return that left, and gives its key. */
function returned(screen: Screen, rental: object = RETURNED) {
  const request = sent(screen);
  request.flush(ok(rental));
  screen.harness.detectChanges();
  return keyOf(request);
}

describe('return, returning', () => {
  it('UT-091 says that it is registering the return, with the button closed', async () => {
    const screen = await confirming();

    tap(screen, 'Confirm the return');

    expect(status(screen)).toEqual(['Registering the return']);
    expect(screen.button('Confirm the return').disabled).toBe(true);
    expect(actions(screen)).toEqual(['Confirm the return']);
    expect(facts(screen)).toEqual(CLOSING);
    const request = sent(screen);
    expect(request.request.body).toEqual({ returnDate: '2030-06-14' });
    expect(keyOf(request)).toMatch(/^[0-9a-f-]{36}$/);
  });

  it('sends one request for two presses before the screen is drawn again', async () => {
    const screen = await confirming();

    screen.button('Confirm the return').click();
    screen.button('Confirm the return').click();
    screen.harness.detectChanges();

    sent(screen);
  });

  it('UT-092 says that it was returned, with what was charged and asked for, and leads to the payment', async () => {
    const screen = await confirming();
    tap(screen, 'Confirm the return');

    returned(screen);

    expect(screen.said('h1')).toEqual(['Motorcycle returned']);
    expect(status(screen)).toEqual([DONE]);
    expect(facts(screen)).toEqual(CLOSING);
    expect(actions(screen)).toEqual(['Follow the payment']);
    expect(screen.link('Follow the payment').getAttribute('href')).toBe(PAYMENT);
  });

  it('UT-092 shows the date and the amount of the answer of the return, and the days used of the simulation (D300)', async () => {
    const screen = await confirming();
    tap(screen, 'Confirm the return');

    returned(screen, { ...RETURNED, returnDate: '2030-06-15T00:00:00', finalAmount: 138 });

    expect(status(screen)).toEqual(['✓Returned. R$ 138.00. The charge was asked for']);
    expect(facts(screen)).toEqual(['Return date15 June 2030', 'Days used3', 'Final amountR$ 138.00']);
  });
});

const NOT_ACTIVE = problem(409, 'Rental is not active');

describe('return, a rental that is not active', () => {
  async function notActive(screen: Screen) {
    expect(screen.said('h1')).toEqual(['Return the motorcycle']);
    expect(alert(screen)).toEqual(['Rental is not active']);
    expect(screen.said('p.ended')).toEqual(['It was already returned.']);
    expect(actions(screen)).toEqual(['See the rental']);
    expect(screen.link('See the rental').getAttribute('href')).toBe(`/rentals/${ACTIVE.id}`);
    expect(screen.all('input, .facts')).toEqual([]);
  }

  it('UT-094 says so when the amount is asked', async () => {
    const screen = await opened();
    tap(screen, 'See the amount');

    refuse(screen, SIMULATE, NOT_ACTIVE);

    await notActive(screen);
  });

  it('UT-094 says so when the return is confirmed', async () => {
    const screen = await confirming();
    tap(screen, 'Confirm the return');

    refuse(screen, RETURN, NOT_ACTIVE);

    await notActive(screen);
  });

  it('UT-094 says so when the address of a returned rental is opened, and asks for no return', async () => {
    const screen = await opened(RETURNED);

    await notActive(screen);
    screen.http.expectNone(() => true);
  });
});

/** The return of this day is confirmed and refused: gives the key that was sent. */
function refuseReturn(screen: Screen, body: Problem) {
  tap(screen, 'Confirm the return');
  return refuse(screen, RETURN, body).headers.get('Idempotency-Key')!;
}

describe('return, a return refused for its date', () => {
  async function refusedWith(body: Problem, sentence: string) {
    const screen = await confirming();

    refuseReturn(screen, body);

    expect(screen.said('h1')).toEqual(['Return the motorcycle']);
    expect(alert(screen)).toEqual([sentence]);
    expect(dateField(screen).value).toBe('2030-06-14');
    expect(dateField(screen).getAttribute('aria-invalid')).toBe('true');
    expect(actions(screen)).toEqual(['Choose the date again']);
  }

  it('UT-095 says that the date is before today, and offers to choose it again', () => refusedWith(BEFORE_TODAY, BEFORE_TODAY.detail));

  it('UT-096 says that the date is after the expected end, and offers to choose it again', () => refusedWith(AFTER_END, AFTER_END.detail));

  it.each<[string, Problem, string]>([
    ['before the start', BEFORE_START, BEFORE_START.detail],
    ['with a field that the API does not accept', REQUIRED, 'Return date is required'],
  ])('says the same of a return %s', (_, body, sentence) => refusedWith(body, sentence));

  it('goes back to the form with the date that was typed', async () => {
    const screen = await confirming();
    refuseReturn(screen, AFTER_END);

    tap(screen, 'Choose the date again');

    expect(alert(screen)).toEqual([]);
    expect(dateField(screen).value).toBe('2030-06-14');
    expect(actions(screen)).toEqual(['See the amount']);
    screen.http.expectNone(() => true);
  });

  it('sends another key for another date, because the old one would repeat the refusal', async () => {
    const screen = await confirming();
    const first = refuseReturn(screen, AFTER_END);
    type(screen, '2030-06-18');
    tap(screen, 'See the amount');
    answerAmount(screen, ON_DAY);
    tap(screen, 'Return this motorcycle');

    tap(screen, 'Confirm the return');

    const request = sent(screen);
    expect(request.request.body).toEqual({ returnDate: '2030-06-18' });
    expect(keyOf(request)).not.toBe(first);
  });
});

const NO_ANSWER = 'No answer arrived. Try again: the motorcycle will not be returned twice';
const TOO_MANY = problem(429, 'Too many requests. Try again in 60 seconds');
const BROKEN = problem(500, FAILED);

/** The return that left gets no answer: gives its key. */
function lose(screen: Screen) {
  const request = sent(screen);
  request.error(new ProgressEvent('error'));
  screen.harness.detectChanges();
  return keyOf(request);
}

describe('return, an end that is not known', () => {
  it('says that the rental was not found under the title of the return, not of its confirmation', async () => {
    const screen = await confirming();

    refuseReturn(screen, problem(404, 'Rental not found'));

    expect(screen.said('h1')).toEqual(['Return the motorcycle']);
    expect(alert(screen)).toEqual(['Rental not found']);
  });

  it('UT-097 says that no answer arrived, and returns once by trying again with the same key and date', async () => {
    const screen = await confirming();
    tap(screen, 'Confirm the return');
    const key = lose(screen);

    expect(screen.said('h1')).toEqual(['Confirm the return']);
    expect(alert(screen)).toEqual([NO_ANSWER]);
    expect(facts(screen)).toEqual(CLOSING);
    expect(actions(screen)).toEqual(['Try again']);
    tap(screen, 'Try again');
    const repeat = sent(screen);
    repeat.flush(ok(RETURNED));
    screen.harness.detectChanges();

    expect(keyOf(repeat)).toBe(key);
    expect(repeat.request.body).toEqual({ returnDate: '2030-06-14' });
    expect(status(screen)).toEqual([DONE]);
  });

  it('says that no answer arrived after 30 seconds, and cancels the request', async () => {
    const screen = await confirming();
    vi.useFakeTimers();
    tap(screen, 'Confirm the return');
    const request = sent(screen);

    vi.advanceTimersByTime(30_000);
    screen.harness.detectChanges();

    expect(request.cancelled).toBe(true);
    expect(alert(screen)).toEqual([NO_ANSWER]);
  });

  async function keptAfter(body: Problem & { detail: string }) {
    const screen = await confirming();
    const key = refuseReturn(screen, body);

    expect(alert(screen)).toEqual([body.detail]);
    expect(facts(screen)).toEqual(CLOSING);
    expect(actions(screen)).toEqual(['Try again']);
    expect(screen.page().textContent).not.toContain('Nothing was stored');
    tap(screen, 'Try again');
    expect(returned(screen)).toBe(key);
  }

  it('UT-097 shows the error of a 500, keeps the date and the amount, and uses the same key again (PA-102)', () => keptAfter(BROKEN));

  it('does the same after a 429', () => keptAfter(TOO_MANY));

  it('says nothing of how the return ended while it leads away after a 403', async () => {
    const screen = await confirming();
    tap(screen, 'Confirm the return');

    refuse(screen, RETURN, problem(403, 'Forbidden'));
    await screen.harness.fixture.whenStable();

    expect(alert(screen)).toEqual([]);
    expect(url()).toBe('/signin/forbidden');
  });
});

const STILL_RUNNING = problem(409, 'The first request with this Idempotency-Key is still running. Try again in a moment');
const RUNNING = 'Your first request is still being processed. Trying again in a moment';

function pass(screen: Screen, milliseconds = 3000) {
  vi.advanceTimersByTime(milliseconds);
  screen.harness.detectChanges();
}

/** Confirms, with the clock of the test, and is told that the first request still runs. */
async function stillRunning() {
  const screen = await confirming();
  vi.useFakeTimers();
  const key = refuseReturn(screen, STILL_RUNNING);
  return { screen, key };
}

describe('return, the first request still running', () => {
  it('UT-098 asks again each 3 seconds with the same key, and then shows the return', async () => {
    const { screen, key } = await stillRunning();

    expect(screen.said('h1')).toEqual(['Confirm the return']);
    expect(status(screen)).toEqual([RUNNING]);
    expect(screen.button('Confirm the return').disabled).toBe(true);
    expect(actions(screen)).toEqual(['Confirm the return']);
    pass(screen, 2999);
    screen.http.expectNone(RETURN);
    pass(screen, 1);
    expect(refuse(screen, RETURN, STILL_RUNNING).headers.get('Idempotency-Key')).toBe(key);
    pass(screen);
    expect(returned(screen)).toBe(key);

    expect(status(screen)).toEqual([DONE]);
  });

  it('UT-098 ends in "Rental is not active" when the first request died after it returned (FT-104)', async () => {
    const { screen } = await stillRunning();
    pass(screen);

    refuse(screen, RETURN, NOT_ACTIVE);

    expect(alert(screen)).toEqual(['Rental is not active']);
    expect(actions(screen)).toEqual(['See the rental']);
  });

  it('stops asking after 90 seconds, says that no answer arrived, and "Try again" sends the same key', async () => {
    const { screen, key } = await stillRunning();

    for (let repeat = 1; repeat <= 30; repeat++) {
      expect(status(screen)).toEqual([RUNNING]);
      pass(screen);
      refuse(screen, RETURN, STILL_RUNNING);
    }

    expect(alert(screen)).toEqual([NO_ANSWER]);
    pass(screen);
    screen.http.expectNone(RETURN);
    tap(screen, 'Try again');
    expect(keyOf(sent(screen))).toBe(key);
  });
});

const RENT = 'http://api.test/api/rentals';

/** A request to rent M1 for 7 days, from the page: its answer is never received, or is. */
function rent(screen: Screen, answered = false) {
  TestBed.inject(Renting).rent({ motorcycle: BIKES[0], plan: PLANS[0] }).subscribe({ error: () => undefined });
  const request = screen.http.expectOne(RENT);
  if (answered) {
    request.flush(ok(ACTIVE), { status: 201, statusText: 'Created' });
  } else {
    request.error(new ProgressEvent('error'));
  }
  return request.request.headers.get('Idempotency-Key')!;
}

describe('return, what it changes in the rental screens (D302)', () => {
  it.each([
    ['answered', (screen: Screen) => returned(screen)],
    ['lost', (screen: Screen) => lose(screen)],
  ])('rents the same again with another key after a lost rental and its return, %s', async (_, end) => {
    const screen = await opened();
    const first = rent(screen);
    type(screen, '2030-06-14');
    tap(screen, 'See the amount');
    answerAmount(screen);
    tap(screen, 'Return this motorcycle');
    tap(screen, 'Confirm the return');

    end(screen);

    expect(TestBed.inject(Renting).unsure()).toBe(false);
    expect(rent(screen)).not.toBe(first);
  });
});

describe('return, leaving the screen', () => {
  it('cancels the simulation', async () => {
    const screen = await opened();
    tap(screen, 'See the amount');
    const request = simulation(screen);

    await screen.harness.navigateByUrl('/registration');

    expect(request.cancelled).toBe(true);
  });

  it('cancels the return', async () => {
    const screen = await confirming();
    tap(screen, 'Confirm the return');
    const request = sent(screen);

    await screen.harness.navigateByUrl('/registration');

    expect(request.cancelled).toBe(true);
  });

  it('asks no more when it is left between repeats', async () => {
    const { screen } = await stillRunning();

    await screen.harness.navigateByUrl('/registration');
    screen.http.match(() => true);
    pass(screen, 90_000);

    screen.http.expectNone(RETURN);
  });
});

describe('return, the focus and the period', () => {
  const title = (screen: Screen) => screen.all('h1')[0];

  async function focused(screen: Screen) {
    await screen.harness.fixture.whenStable();
    return document.activeElement;
  }

  it('moves the focus to the title when it opens and as each state arrives, for who uses the keyboard', async () => {
    const screen = await opened();
    const onTitle = async () => {
      expect(await focused(screen)).toBe(title(screen));
      title(screen).blur();
    };
    await onTitle();
    tap(screen, 'See the amount');
    await onTitle();
    answerAmount(screen);
    await onTitle();
    tap(screen, 'Return this motorcycle');
    await onTitle();
    tap(screen, 'Go back');
    await onTitle();
    tap(screen, 'Return this motorcycle');
    tap(screen, 'Confirm the return');
    await onTitle();
    lose(screen);
    await onTitle();
    tap(screen, 'Try again');
    refuse(screen, RETURN, AFTER_END);
    await onTitle();
    tap(screen, 'Choose the date again');

    expect(await focused(screen)).toBe(dateField(screen));
  });

  it('moves it as a return is done', async () => {
    const screen = await confirming();
    tap(screen, 'Confirm the return');
    title(screen).blur();
    returned(screen);
    expect(await focused(screen)).toBe(title(screen));
  });

  it('moves it as a simulation fails', async () => {
    const screen = await opened();
    await focused(screen);
    tap(screen, 'See the amount');
    await focused(screen);
    title(screen).blur();

    refuse(screen, SIMULATE, problem(500, FAILED));

    expect(await focused(screen)).toBe(title(screen));
  });

  it('does not write back what is being typed', async () => {
    const screen = await opened();
    const field = dateField(screen);
    const written = vi.fn();
    // the DOM of the test has no half-typed date: a browser then tells an empty value, and a write of it would erase the field
    Object.defineProperty(field, 'value', { configurable: true, get: () => '', set: written });

    field.dispatchEvent(new Event('input'));
    screen.harness.detectChanges();

    expect(written).not.toHaveBeenCalled();
  });

  it('has the date again in the field that "Go back" makes anew', async () => {
    const screen = await amount(LATE);
    tap(screen, 'Return this motorcycle');
    tap(screen, 'Go back');

    expect(dateField(screen).value).toBe(LATE.returnDate.slice(0, 10));
  });

  it('leaves it on the date while the date is typed', async () => {
    const screen = await amount();
    await focused(screen);
    dateField(screen).focus();

    type(screen, '2030-06-18');

    expect(await focused(screen)).toBe(dateField(screen));
  });

  it.each([
    ['in one month', '2030-06-11', '2030-06-18', '11 to 18 June 2030'],
    ['in two months', '2030-06-11', '2030-07-11', '11 June to 11 July 2030'],
    ['in two years', '2030-12-20', '2031-01-03', '20 December 2030 to 3 January 2031'],
  ])('says the period %s', async (_, start, end, said) => {
    const screen = await opened({ ...ACTIVE, startDate: `${start}T00:00:00`, expectedEndDate: `${end}T00:00:00` });

    expect(screen.said('p.period')).toEqual([`Your rental of 7 days, ${said}.`]);
  });
});

describe('return, on to the payment', () => {
  /** Returned, with the screen reached from another one and the clock of the test before the answer. */
  async function doneFromElsewhere() {
    today(14);
    const screen = await openedAsDriver('/nowhere');
    await screen.harness.navigateByUrl(ADDRESS);
    answerRead(screen);
    tap(screen, 'See the amount');
    answerAmount(screen);
    tap(screen, 'Return this motorcycle');
    vi.useFakeTimers();
    tap(screen, 'Confirm the return');
    returned(screen);
    return screen;
  }

  async function wait(screen: Screen, milliseconds: number) {
    await vi.advanceTimersByTimeAsync(milliseconds);
    screen.harness.detectChanges();
  }

  /** "Back" does not end in the return of a rental that is not active (D328). */
  function theReturnIsNotBehind() {
    const location = TestBed.inject(Location);
    expect(location.path()).toBe(PAYMENT);
    location.back();
    expect(location.path()).toBe('/nowhere');
  }

  it('UT-092 goes to the payment by itself after 3 seconds, in the place of the return in the history', async () => {
    const screen = await doneFromElsewhere();

    await wait(screen, 2999);
    expect(url()).toBe(ADDRESS);
    await wait(screen, 1);

    expect(url()).toBe(PAYMENT);
    expect(screen.said('h1')).toEqual(['Payment of the rental']);
    screen.http.expectOne(RENTAL_URL);
    theReturnIsNotBehind();
  });

  it('UT-092 goes to the payment by the link, in the place of the return in the history', async () => {
    const screen = await doneFromElsewhere();

    screen.link('Follow the payment').click();
    await wait(screen, 0);

    expect(url()).toBe(PAYMENT);
    expect(screen.said('h1')).toEqual(['Payment of the rental']);
    theReturnIsNotBehind();
  });

  it('UT-092 opens nothing when the screen was left before the 3 seconds', async () => {
    const screen = await doneFromElsewhere();
    expect(status(screen)).toEqual([DONE]);
    await wait(screen, 2999);

    await screen.harness.navigateByUrl('/nowhere');
    await wait(screen, 60_000);

    expect(url()).toBe('/nowhere');
    screen.http.expectNone(RENTAL_URL);
  });
});
