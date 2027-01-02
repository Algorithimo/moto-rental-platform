import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { ACTIVE } from '../api/testing';
import { ok, openedAt } from '../motorcycles/testing';
import { openedAsDriver } from '../registration/testing';
import { RETURNED } from './testing';

const RENTAL_URL = `http://api.test/api/rentals/${ACTIVE.id}`;
const ADDRESS = `/rentals/${ACTIVE.id}/payment`;

const PAID = { ...RETURNED, paymentStatus: 'Paid' };
const REFUSED = { ...RETURNED, paymentStatus: 'Refused' };
const NEVER_ASKED = { ...RETURNED, paymentStatus: null };

const FAILED = 'An error occurred while processing your request';
const STOPPED = 'Live updates stopped. Reconnecting; the state will be read again';
const LATE = 'The confirmation has not arrived. The rental stays waiting for payment';

type Screen = Awaited<ReturnType<typeof openedAsDriver>>;

/** What each kind of message says, with the role that tells it to who does not see the screen. */
const waiting = (screen: Screen) => screen.said('.message.busy[role="status"] p');
const good = (screen: Screen) => screen.said('.message.good[role="status"] p');
const bad = (screen: Screen) => screen.said('.message.bad[role="alert"] p');
const messages = (screen: Screen) => screen.said('.message p');
const actions = (screen: Screen) => screen.said('.actions > *');

/** The screen, opened from another one with the clock of the test, so that every wait of it is of this clock. */
async function onTheAddress() {
  const screen = await openedAsDriver('/nowhere');
  vi.useFakeTimers();
  await screen.harness.navigateByUrl(ADDRESS);
  screen.harness.detectChanges();
  return screen;
}

function answer(screen: Screen, rental: object) {
  screen.http.expectOne(RENTAL_URL).flush(ok(rental));
  screen.harness.detectChanges();
}

/** The screen with its first read answered. */
async function opened(rental: object = RETURNED) {
  const screen = await onTheAddress();
  answer(screen, rental);
  return screen;
}

function pass(screen: Screen, milliseconds: number) {
  vi.advanceTimersByTime(milliseconds);
  screen.harness.detectChanges();
}

/** The question that leaves 5 seconds after the last answer, and not before. */
function question(screen: Screen) {
  pass(screen, 4999);
  screen.http.expectNone(RENTAL_URL);
  pass(screen, 1);
  return screen.http.expectOne(RENTAL_URL);
}

function asks(screen: Screen, rental: object) {
  question(screen).flush(ok(rental));
  screen.harness.detectChanges();
}

function noAnswer(screen: Screen) {
  question(screen).error(new ProgressEvent('error'));
  screen.harness.detectChanges();
}

function asksNoMore(screen: Screen) {
  pass(screen, 120_000);
  screen.http.expectNone(RENTAL_URL);
}

function seeTheRental(screen: Screen) {
  expect(actions(screen)).toEqual(['See the rental']);
  expect(screen.link('See the rental').getAttribute('href')).toBe(`/rentals/${ACTIVE.id}`);
  expect(screen.link('See the rental').classList).toContain('second');
}

function theAmount(screen: Screen) {
  expect(screen.said('.amount')).toEqual(['R$ 114.00']);
  expect(screen.said('.simulated')).toEqual(['Simulated payment: no real money moves']);
}

afterEach(() => vi.useRealTimers());

describe('payment, the screen and its read', () => {
  it('asks for the role of the driver', async () => {
    const screen = await openedAt(ADDRESS);

    expect(TestBed.inject(Router).url).toBe('/signin/forbidden');
    screen.http.expectNone(RENTAL_URL);
  });

  it('says that the rental is being loaded', async () => {
    const screen = await openedAsDriver(ADDRESS);

    expect(screen.said('h1')).toEqual(['Payment of the rental']);
    expect(waiting(screen)).toEqual(['Loading the rental']);
    screen.http.expectOne(RENTAL_URL);
  });

  it.each([404, 400])('says that the rental was not found after a %i, and leads to the rentals', async (code) => {
    const screen = await onTheAddress();

    screen.http.expectOne(RENTAL_URL).flush({ status: code, detail: 'Rental not found' }, { status: code, statusText: 'Refused' });
    screen.harness.detectChanges();

    expect(screen.said('h1')).toEqual(['Payment of the rental']);
    expect(bad(screen)).toEqual(['Rental not found']);
    expect(actions(screen)).toEqual(['See my rentals']);
    expect(screen.link('See my rentals').getAttribute('href')).toBe('/rentals');
    asksNoMore(screen);
  });

  it('shows the sentence of the API after a failed read, and asks nothing before "Try again"', async () => {
    const screen = await onTheAddress();

    screen.http.expectOne(RENTAL_URL).flush({ detail: FAILED }, { status: 500, statusText: 'Error' });
    screen.harness.detectChanges();

    expect(screen.said('h1')).toEqual(['Payment of the rental']);
    expect(bad(screen)).toEqual([FAILED]);
    asksNoMore(screen);
    screen.button('Try again').click();
    screen.harness.detectChanges();
    expect(waiting(screen)).toEqual(['Loading the rental']);
    answer(screen, RETURNED);
    expect(waiting(screen)).toEqual(['Waiting for payment']);
    asks(screen, PAID);
    expect(good(screen)).toEqual(['Payment confirmed']);
  });

  it('moves the focus to the title when it opens, for who uses the keyboard', async () => {
    const screen = await openedAsDriver(ADDRESS);

    answer(screen, RETURNED);
    await screen.harness.fixture.whenStable();

    expect(document.activeElement).toBe(screen.all('h1')[0]);
    expect(waiting(screen)).toEqual(['Waiting for payment']);
  });
});

describe('payment, asking again', () => {
  it('UT-099 says that it waits, with the amount and the sentence of the simulation, and asks after 5 seconds', async () => {
    const screen = await opened();

    expect(screen.said('h1')).toEqual(['Payment of the rental']);
    expect(waiting(screen)).toEqual(['Waiting for payment']);
    expect(messages(screen)).toEqual(['Waiting for payment']);
    theAmount(screen);
    expect(actions(screen)).toEqual([]);
    question(screen);
  });

  it('UT-100 says that it was confirmed at the next question, with no reload, and asks nothing more', async () => {
    const screen = await opened();
    asks(screen, RETURNED);
    const title = screen.all('h1')[0];
    title.blur();

    const request = question(screen);
    expect(messages(screen)).toEqual(['Waiting for payment']);
    request.flush(ok(PAID));
    screen.harness.detectChanges();

    expect(good(screen)).toEqual(['Payment confirmed']);
    expect(messages(screen)).toEqual(['Payment confirmed']);
    theAmount(screen);
    seeTheRental(screen);
    expect(document.activeElement).not.toBe(title);
    asksNoMore(screen);
  });

  it('asks nothing of a rental that is already paid', async () => {
    const screen = await opened(PAID);

    expect(good(screen)).toEqual(['Payment confirmed']);
    theAmount(screen);
    seeTheRental(screen);
    asksNoMore(screen);
  });

  it('UT-101 says that the updates stopped after no answer and after a 500, and then the state of now: still waiting', async () => {
    const screen = await opened();

    noAnswer(screen);
    expect(bad(screen)).toEqual([STOPPED]);
    expect(messages(screen)).toEqual([STOPPED]);
    theAmount(screen);

    question(screen).flush({ detail: FAILED }, { status: 500, statusText: 'Error' });
    screen.harness.detectChanges();
    expect(messages(screen)).toEqual([STOPPED]);
    theAmount(screen);

    asks(screen, RETURNED);
    expect(waiting(screen)).toEqual(['Waiting for payment']);
    expect(messages(screen)).toEqual(['Waiting for payment']);
  });

  it('UT-101 shows the confirmation that came while the updates were stopped', async () => {
    const screen = await opened();
    noAnswer(screen);
    expect(bad(screen)).toEqual([STOPPED]);

    asks(screen, PAID);

    expect(good(screen)).toEqual(['Payment confirmed']);
    expect(messages(screen)).toEqual(['Payment confirmed']);
    seeTheRental(screen);
    asksNoMore(screen);
  });

  it('UT-102 says after 60 seconds that the confirmation has not arrived, goes on asking, and shows it later', async () => {
    const screen = await opened();
    for (let asked = 1; asked <= 11; asked++) {
      asks(screen, RETURNED);
    }
    pass(screen, 4999);
    expect(messages(screen)).toEqual(['Waiting for payment']);

    pass(screen, 1);
    answer(screen, RETURNED);
    expect(bad(screen)).toEqual([LATE]);
    expect(messages(screen)).toEqual([LATE]);
    theAmount(screen);
    expect(actions(screen)).toEqual([]);

    // "stopped" is said before "late"
    noAnswer(screen);
    expect(messages(screen)).toEqual([STOPPED]);
    asks(screen, RETURNED);
    expect(messages(screen)).toEqual([LATE]);

    asks(screen, PAID);
    expect(good(screen)).toEqual(['Payment confirmed']);
    expect(messages(screen)).toEqual(['Payment confirmed']);
    asksNoMore(screen);
  });

  it('says that the payment was refused, goes on asking, and shows that it was paid later', async () => {
    const screen = await opened();

    asks(screen, REFUSED);
    expect(bad(screen)).toEqual(['Payment refused']);
    expect(messages(screen)).toEqual(['Payment refused']);
    theAmount(screen);
    seeTheRental(screen);
    // past the 60 seconds, which are of who waits
    for (let asked = 1; asked <= 12; asked++) {
      asks(screen, REFUSED);
    }
    expect(messages(screen)).toEqual(['Payment refused']);

    asks(screen, PAID);
    expect(good(screen)).toEqual(['Payment confirmed']);
    seeTheRental(screen);
    asksNoMore(screen);
  });

  it('asks too when the rental is read as refused', async () => {
    const screen = await opened(REFUSED);

    expect(bad(screen)).toEqual(['Payment refused']);
    asks(screen, PAID);
    expect(good(screen)).toEqual(['Payment confirmed']);
  });

  it('says that no charge was asked of a rental with no payment, and asks nothing', async () => {
    const screen = await opened(NEVER_ASKED);

    expect(screen.said('h1')).toEqual(['Payment of the rental']);
    expect(screen.said('main p')).toEqual(['No charge was asked for this rental']);
    expect(screen.all('.message, .amount, .simulated')).toEqual([]);
    seeTheRental(screen);
    asksNoMore(screen);
  });
});

describe('payment, when it stops asking', () => {
  it('asks no more when it is left between two questions', async () => {
    const screen = await opened();
    asks(screen, RETURNED);

    await screen.harness.navigateByUrl('/nowhere');

    asksNoMore(screen);
  });

  it('cancels the question under way when it is left, and asks no more', async () => {
    const screen = await opened();
    const request = question(screen);

    await screen.harness.navigateByUrl('/nowhere');

    expect(request.cancelled).toBe(true);
    asksNoMore(screen);
  });

  it('sends no second question beside a slow one, which ends after 30 seconds as one with no answer', async () => {
    const screen = await opened();
    const slow = question(screen);

    pass(screen, 29_999);
    screen.http.expectNone(RENTAL_URL);
    expect(slow.cancelled).toBe(false);

    pass(screen, 1);
    expect(slow.cancelled).toBe(true);
    expect(bad(screen)).toEqual([STOPPED]);
    asks(screen, PAID);
    expect(good(screen)).toEqual(['Payment confirmed']);
  });
});
