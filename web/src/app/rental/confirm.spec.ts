import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { Driver, Rental } from '../api/api-client';
import { DRIVER, FakeProvider, tokensOf } from '../auth/testing';
import { ok, openedAt, pageOf } from '../motorcycles/testing';
import { D1, ME, NO_PHOTO, openedAsDriver } from '../registration/testing';
import { AVAILABLE_URL, BIKES, PLANS, PLANS_URL } from './testing';

const URL = 'http://api.test/api/rentals';

/** What the API answered for a rental of the first motorcycle, with the days of the functional cases. */
const RENTAL = {
  id: '8a820e54-608f-4a22-bf88-d4fa97cdcdfd',
  motorcycleId: BIKES[0].id,
  motorcycleModel: 'Model A',
  motorcyclePlate: 'ABC1D23',
  driverId: '0c10cb5d-f6f8-416b-95b3-3286a90986ea',
  plan: 'Days7',
  startDate: '2030-06-11T00:00:00',
  expectedEndDate: '2030-06-18T00:00:00',
  endDate: null,
  dailyRate: 30,
  totalAmount: 210,
  status: 'Active',
  returnDate: null,
  penaltyAmount: null,
  additionalAmount: null,
  finalAmount: null,
  paymentStatus: null,
  createdAt: '2027-01-01T22:46:10.6042005Z',
  updatedAt: '2027-01-01T22:46:10.6042007Z',
} satisfies Rental & Record<string, unknown>;

type Screen = Awaited<ReturnType<typeof openedAsDriver>>;

/** The list is read, and the motorcycle of this index is chosen: the screen is the confirmation. */
async function chooseFrom(screen: Screen, motorcycle = 0, plan = 0) {
  screen.http.expectOne(PLANS_URL).flush(ok(PLANS));
  screen.http.expectOne(`${AVAILABLE_URL}?page=1`).flush(ok(pageOf(BIKES.slice(0, 5), 1, 6)));
  screen.harness.detectChanges();
  (screen.all('input[type="radio"]')[plan] as HTMLInputElement).click();
  await screen.harness.fixture.whenStable();
  screen.all('.cards button')[motorcycle].click();
  await screen.harness.fixture.whenStable();
  screen.harness.detectChanges();
}

async function confirming(motorcycle = 0, plan = 0) {
  const screen = await openedAsDriver('/rent');
  await chooseFrom(screen, motorcycle, plan);
  return screen;
}

/** Presses and draws, without waiting: also with the clock of a test. */
function tap(screen: Screen, name: string) {
  screen.button(name).click();
  screen.harness.detectChanges();
}

const sent = (screen: Screen) => screen.http.expectOne(URL);

function created(screen: Screen, rental: Rental = RENTAL) {
  sent(screen).flush(ok(rental), { status: 201, statusText: 'Created' });
  screen.harness.detectChanges();
}

const facts = (screen: Screen) => screen.said('.facts > div');
const actions = (screen: Screen) => screen.said('.actions > *');
const url = () => TestBed.inject(Router).url;

const SUMMARY = ['Plan7 days', 'Starts11 June 2030', 'Expected end18 June 2030', 'A dayR$ 30.00', 'TotalR$ 210.00'];

afterEach(() => vi.useRealTimers());

describe('rent, the confirmation', () => {
  it('UT-058 shows the motorcycle, the plan, its days and amounts, and sends nothing', async () => {
    const screen = await confirming();

    expect(screen.said('h1')).toEqual(['Check and confirm']);
    expect(screen.said('.bike .plate')).toEqual(['ABC1D23']);
    expect(screen.said('.bike p')).toEqual(['Model A2027']);
    expect(facts(screen)).toEqual(SUMMARY);
    expect(actions(screen)).toEqual(['Confirm the rental', 'Change plan or motorcycle']);
    expect(screen.said('[role="status"], [role="alert"]')).toEqual([]);
    screen.http.expectNone(URL);
  });

  it('moves the focus to the title when it opens and as each state arrives, for who uses the keyboard', async () => {
    const screen = await confirming();
    const title = () => screen.all('h1')[0];
    const focused = async () => {
      await screen.harness.fixture.whenStable();
      return document.activeElement;
    };
    expect(await focused()).toBe(title());

    tap(screen, 'Confirm the rental');
    expect(await focused()).toBe(title());
    title().blur();
    lose(screen);
    expect(await focused()).toBe(title());
    title().blur();
    pressAndRent(screen, 'Try again');
    expect(await focused()).toBe(title());
  });

  it('UT-059 says that it is renting, with the button closed, and sends one request for two presses', async () => {
    const screen = await confirming();

    screen.button('Confirm the rental').click();
    screen.button('Confirm the rental').click();
    screen.harness.detectChanges();

    expect(screen.said('[role="status"]')).toEqual(['Renting']);
    expect(screen.button('Confirm the rental').disabled).toBe(true);
    expect(actions(screen)).toEqual(['Confirm the rental']);
    expect(sent(screen).request.body).toEqual({ motorcycleId: BIKES[0].id, plan: 'Days7' });
  });

  it('UT-060 says that it was rented, shows the rental, and Back does not bring the confirmation again', async () => {
    const screen = await confirming();
    TestBed.inject(Router).setUpLocationChangeListener();

    await screen.press('Confirm the rental');
    created(screen);

    expect(screen.said('h1')).toEqual(['Rental confirmed']);
    expect(screen.said('[role="status"]')).toEqual(['✓Rented. It starts tomorrow, 11 June 2030']);
    expect(screen.said('.bike .plate')).toEqual(['ABC1D23']);
    expect(screen.said('.bike p')).toEqual(['Model A2027']);
    expect(facts(screen)).toEqual(SUMMARY);
    expect(actions(screen)).toEqual(['See my rentals']);

    await screen.press('See my rentals', 'a');
    expect(url()).toBe('/rentals');
    screen.http.match(() => true);
    TestBed.inject(Location).back();
    await vi.waitFor(() => expect(url()).toBe('/rent'));
    screen.harness.detectChanges();
    screen.http.expectOne(`${AVAILABLE_URL}?page=1`);
  });

  it('goes to the list when nothing was chosen, and Back does not return to the empty confirmation', async () => {
    const screen = await openedAsDriver('/registration');
    TestBed.inject(Router).setUpLocationChangeListener();
    const location = TestBed.inject(Location);
    // an address that is already in the history of the browser, as a typed one: it arrives by the browser, not by the app
    location.go('/rent/confirm');
    location.back();
    await screen.harness.fixture.whenStable();
    location.forward();

    await vi.waitFor(() => expect(url()).toBe('/rent'));
    expect(location.path()).toBe('/rent');
    location.back();
    await vi.waitFor(() => expect(url()).toBe('/registration'));
  });

  it('goes back to the list with the same plan chosen', async () => {
    const screen = await confirming(1, 2);

    await screen.press('Change plan or motorcycle', 'a');
    screen.http.expectOne(PLANS_URL).flush(ok(PLANS));
    screen.http.expectOne(`${AVAILABLE_URL}?page=1`).flush(ok(pageOf(BIKES.slice(0, 5), 1, 6)));
    screen.harness.detectChanges();

    expect(url()).toBe('/rent');
    expect((screen.all('input[type="radio"]')[2] as HTMLInputElement).checked).toBe(true);
  });

  it('shows the days of the answer when midnight passed, and the plate that the motorcycle has now', async () => {
    const screen = await confirming();

    tap(screen, 'Confirm the rental');
    created(screen, { ...RENTAL, motorcyclePlate: 'ABC9Z99', startDate: '2030-06-12T00:00:00', expectedEndDate: '2030-06-19T00:00:00' });

    expect(screen.said('[role="status"]')).toEqual(['✓Rented. It starts tomorrow, 12 June 2030']);
    expect(screen.said('.bike .plate')).toEqual(['ABC9Z99']);
    expect(facts(screen).slice(1, 3)).toEqual(['Starts12 June 2030', 'Expected end19 June 2030']);
  });
});

/** A refusal as the API writes it (ADR 0007), copied from a running copy of it. */
const problem = (status: number, title: string, detail: string) => ({ title, status, detail, traceId: '016f16f7c763f951f9f00e811d6a99c3' });
const NOT_REGISTERED = problem(409, 'Conflict', 'Register as a driver before renting');
const CATEGORY = problem(409, 'Conflict', 'Driver cannot rent. Only drivers with CNH type A or AB are allowed');
const HAS_RENTAL = problem(409, 'Conflict', 'Driver already has an active rental');
const NO_PHOTO_SENT = problem(409, 'Conflict', 'The photo of your driving licence was not received. Send it before renting');
const GONE = problem(404, 'Not Found', 'Motorcycle not found');
const TAKEN = problem(409, 'Conflict', 'Motorcycle is not available');
const BUSY = problem(409, 'Conflict', 'The motorcycle was changed or deleted by another request. Read it again and repeat the operation');
const OTHER_BODY = problem(422, 'Unprocessable Entity', 'This Idempotency-Key was already used with another request. Use a new key for a new request');

type Problem = ReturnType<typeof problem>;

function refused(screen: Screen, body: Problem) {
  const request = sent(screen);
  request.flush(body, { status: body.status, statusText: body.title });
  screen.harness.detectChanges();
  return request.request.headers.get('Idempotency-Key')!;
}

/** Confirms, and receives this refusal. */
function confirmAndRefuse(screen: Screen, body: Problem) {
  tap(screen, 'Confirm the rental');
  return refused(screen, body);
}

/** The read of the registration that follows a 409 with no meaning of its own (D293). */
function registration(screen: Screen, driver: Driver) {
  screen.http.expectOne(ME).flush(ok(driver));
  screen.harness.detectChanges();
}

const alert = (screen: Screen) => screen.said('[role="alert"] p');
/** What the screen says under the sentence of a refusal. */
const advice = (screen: Screen) => screen.said('p.advice');

describe('rent, the refusals', () => {
  it('UT-061 says that a licence of category B cannot rent, and leads to the registration', async () => {
    const screen = await confirming();

    confirmAndRefuse(screen, CATEGORY);
    registration(screen, { ...D1, cnhType: 'B', cnhImageUrl: null, cnhImageReceived: false });

    expect(alert(screen)).toEqual([CATEGORY.detail]);
    expect(advice(screen)).toEqual(['Your licence is of category B.']);
    expect(actions(screen)).toEqual(['See my registration']);
    expect(screen.link('See my registration').getAttribute('href')).toBe('/registration');
    expect(screen.said('.bike .plate')).toEqual(['ABC1D23']);
  });

  it('UT-062 says to return the motorcycle of the active rental, and leads to the rentals', async () => {
    const screen = await confirming();

    confirmAndRefuse(screen, HAS_RENTAL);

    expect(alert(screen)).toEqual([HAS_RENTAL.detail]);
    expect(advice(screen)).toEqual(['Return that motorcycle before renting another.']);
    expect(actions(screen)).toEqual(['See my rentals']);
    expect(screen.link('See my rentals').getAttribute('href')).toBe('/rentals');
  });

  it('UT-063 says that the motorcycle was not found, and reads the list again', async () => {
    const screen = await confirming();

    confirmAndRefuse(screen, GONE);

    expect(alert(screen)).toEqual(['Motorcycle not found']);
    expect(actions(screen)).toEqual(['Choose another motorcycle']);
    await screen.press('Choose another motorcycle', 'a');
    screen.http.expectOne(PLANS_URL);
    screen.http.expectOne(`${AVAILABLE_URL}?page=1`);
  });

  it('UT-064 says that someone rented the motorcycle first and that nothing was charged', async () => {
    const screen = await confirming();

    confirmAndRefuse(screen, TAKEN);

    expect(alert(screen)).toEqual(['Motorcycle is not available']);
    expect(advice(screen)).toEqual(['Someone rented it first. Nothing was charged.']);
    expect(actions(screen)).toEqual(['Choose another motorcycle']);
  });

  it('UT-065 offers to try again when another request holds the motorcycle, with a new key', async () => {
    const screen = await confirming();
    const first = confirmAndRefuse(screen, BUSY);

    expect(alert(screen)).toEqual([BUSY.detail]);
    expect(actions(screen)).toEqual(['Try again', 'Choose another motorcycle']);
    tap(screen, 'Try again');

    expect(screen.said('[role="status"]')).toEqual(['Renting']);
    expect(sent(screen).request.headers.get('Idempotency-Key')).not.toBe(first);
  });

  it('UT-066 asks for the photo by the registration, and accepts the same choice with a new key after it', async () => {
    const screen = await confirming();
    const first = confirmAndRefuse(screen, NO_PHOTO_SENT);
    registration(screen, NO_PHOTO);

    expect(alert(screen)).toEqual([NO_PHOTO_SENT.detail]);
    expect(actions(screen)).toEqual(['Send the photo']);
    expect(screen.link('Send the photo').getAttribute('href')).toBe('/registration/photo');

    await screen.press('Send the photo', 'a');
    screen.http.match(() => true);
    await screen.harness.navigateByUrl('/rent/confirm');
    screen.harness.detectChanges();
    tap(screen, 'Confirm the rental');

    expect(sent(screen).request.headers.get('Idempotency-Key')).not.toBe(first);
  });

  it('UT-067 leads who is not registered to the sign-up', async () => {
    const screen = await confirming();

    confirmAndRefuse(screen, NOT_REGISTERED);
    screen.http.expectOne(ME).flush(problem(404, 'Not Found', 'Driver not found'), { status: 404, statusText: 'Not Found' });
    screen.harness.detectChanges();

    expect(alert(screen)).toEqual(['Register as a driver before renting']);
    expect(actions(screen)).toEqual(['Sign up']);
    expect(screen.link('Sign up').getAttribute('href')).toBe('/registration/sign-up');
  });

  it('shows the sentence of a refusal that nobody foresaw, with the way back to the choice', async () => {
    const screen = await confirming();

    confirmAndRefuse(screen, problem(409, 'Conflict', 'Something new'));
    registration(screen, D1);

    expect(alert(screen)).toEqual(['Something new']);
    expect(advice(screen)).toEqual([]);
    expect(actions(screen)).toEqual(['Change plan or motorcycle']);
  });

  it('shows the sentence of a key used with another request, and reads no registration', async () => {
    const screen = await confirming();

    confirmAndRefuse(screen, OTHER_BODY);

    expect(alert(screen)).toEqual([OTHER_BODY.detail]);
    expect(actions(screen)).toEqual(['Change plan or motorcycle']);
  });

  it.each([429, 500, 0])('keeps the sentence of the refusal when the read of the registration fails with %i', async (status) => {
    const screen = await confirming();
    confirmAndRefuse(screen, NO_PHOTO_SENT);

    screen.http.expectOne(ME).flush(null, { status, statusText: 'Failed' });
    screen.harness.detectChanges();

    expect(alert(screen)).toEqual([NO_PHOTO_SENT.detail]);
    expect(actions(screen)).toEqual(['Change plan or motorcycle']);
  });
});

const STILL_RUNNING = problem(409, 'Conflict', 'The first request with this Idempotency-Key is still running. Try again in a moment');
const TOO_MANY = problem(429, 'Too Many Requests', 'Too many requests. Try again in 60 seconds');
const BROKEN = problem(500, 'Internal Server Error', 'An error occurred while processing your request');

const NO_ANSWER = 'No answer arrived. Try again: you will not rent twice';
const UNSURE = '!We do not know how your last request to rent ended. You may have a rental already. My rentals';
const RUNNING = 'Your first request is still being processed. Trying again in a moment';
const STARTS_ON = '✓Rented. It starts on 11 June 2030';

const keyOf = (request: ReturnType<typeof sent>) => request.request.headers.get('Idempotency-Key')!;
const unsure = (screen: Screen) => screen.said('.unsure');
const status = (screen: Screen) => screen.said('[role="status"]:not(.unsure)');

/** The request gets no answer. */
function lose(screen: Screen) {
  const request = sent(screen);
  request.error(new ProgressEvent('error'));
  screen.harness.detectChanges();
  return keyOf(request);
}

/** Presses and receives the rental, and gives the key that was sent. */
function pressAndRent(screen: Screen, name: string) {
  tap(screen, name);
  const request = sent(screen);
  request.flush(ok(RENTAL), { status: 201, statusText: 'Created' });
  screen.harness.detectChanges();
  return keyOf(request);
}

/** Lets the time of one repeat of "still running" pass. */
function pass(screen: Screen, milliseconds = 3000) {
  vi.advanceTimersByTime(milliseconds);
  screen.harness.detectChanges();
}

/** Confirms, with the clock of the test, and is told that the first request still runs. */
async function stillRunning() {
  const screen = await confirming();
  vi.useFakeTimers();
  const key = confirmAndRefuse(screen, STILL_RUNNING);
  return { screen, key };
}

describe('rent, an end that is not known', () => {
  it('UT-068 says that no answer arrived, keeps the choice and rents by trying again with the same key', async () => {
    const screen = await confirming();
    tap(screen, 'Confirm the rental');
    const key = lose(screen);

    expect(alert(screen)).toEqual([NO_ANSWER]);
    expect(unsure(screen)).toEqual([UNSURE]);
    expect(screen.link('My rentals').getAttribute('href')).toBe('/rentals');
    expect(facts(screen)).toEqual(SUMMARY);
    expect(actions(screen)).toEqual(['Try again']);
    expect(pressAndRent(screen, 'Try again')).toBe(key);

    expect(status(screen)).toEqual([STARTS_ON]);
    expect(unsure(screen)).toEqual([]);
  });

  it('says that no answer arrived after 30 seconds, and cancels the request', async () => {
    const screen = await confirming();
    vi.useFakeTimers();
    tap(screen, 'Confirm the rental');
    const request = sent(screen);

    pass(screen, 30_000);

    expect(request.cancelled).toBe(true);
    expect(alert(screen)).toEqual([NO_ANSWER]);
  });

  it('shows the error of a 500, keeps the choice and says nothing of what was stored (PA-102)', async () => {
    const screen = await confirming();
    const key = confirmAndRefuse(screen, BROKEN);

    expect(alert(screen)).toEqual([BROKEN.detail]);
    expect(unsure(screen)).toEqual([UNSURE]);
    expect(advice(screen)).toEqual([]);
    expect(facts(screen)).toEqual(SUMMARY);
    expect(actions(screen)).toEqual(['Try again']);
    expect(pressAndRent(screen, 'Try again')).toBe(key);
  });

  it('says that there is a rental already when the request that got a 500 had stored it', async () => {
    const screen = await confirming();
    const key = confirmAndRefuse(screen, BROKEN);

    tap(screen, 'Try again');
    expect(refused(screen, HAS_RENTAL)).toBe(key);

    expect(alert(screen)).toEqual([HAS_RENTAL.detail]);
    expect(actions(screen)).toEqual(['See my rentals']);
    expect(unsure(screen)).toEqual([]);
  });

  it('shows the sentence of a first request turned away by the limit, with no doubt, and tries again with the same key', async () => {
    const screen = await confirming();
    const key = confirmAndRefuse(screen, TOO_MANY);

    expect(alert(screen)).toEqual([TOO_MANY.detail]);
    expect(unsure(screen)).toEqual([]);
    expect(actions(screen)).toEqual(['Try again']);
    expect(pressAndRent(screen, 'Try again')).toBe(key);
  });

  it('keeps the doubt of a request with no answer when the next one is turned away by the limit', async () => {
    const screen = await confirming();
    tap(screen, 'Confirm the rental');
    const key = lose(screen);

    tap(screen, 'Try again');
    expect(refused(screen, TOO_MANY)).toBe(key);

    expect(alert(screen)).toEqual([TOO_MANY.detail]);
    expect(unsure(screen)).toEqual([UNSURE]);
  });

  it('UT-069 asks again each 3 seconds while the first request runs, and then shows its rental', async () => {
    const { screen, key } = await stillRunning();

    expect(status(screen)).toEqual([RUNNING]);
    expect(unsure(screen)).toEqual([]);
    expect(screen.button('Confirm the rental').disabled).toBe(true);
    expect(actions(screen)).toEqual(['Confirm the rental']);
    pass(screen, 2999);
    screen.http.expectNone(URL);
    pass(screen, 1);
    expect(refused(screen, STILL_RUNNING)).toBe(key);
    expect(status(screen)).toEqual([RUNNING]);
    pass(screen);
    created(screen);

    expect(status(screen)).toEqual([STARTS_ON]);
  });

  it('ends in "already has a rental" when the first request died after it rented (FT-070)', async () => {
    const { screen } = await stillRunning();
    for (let repeat = 1; repeat < 20; repeat++) {
      pass(screen);
      refused(screen, STILL_RUNNING);
    }

    pass(screen);
    refused(screen, HAS_RENTAL);

    expect(alert(screen)).toEqual([HAS_RENTAL.detail]);
    expect(actions(screen)).toEqual(['See my rentals']);
  });

  it('stops asking after 90 seconds, and "Try again" sends the same key', async () => {
    const { screen, key } = await stillRunning();

    for (let repeat = 1; repeat <= 30; repeat++) {
      expect(status(screen)).toEqual([RUNNING]);
      pass(screen);
      refused(screen, STILL_RUNNING);
    }

    expect(alert(screen)).toEqual([NO_ANSWER]);
    expect(unsure(screen)).toEqual([UNSURE]);
    pass(screen);
    screen.http.expectNone(URL);
    expect(pressAndRent(screen, 'Try again')).toBe(key);
  });

  it.each<[string, number, Problem | null, string]>([
    ['no answer', 0, null, NO_ANSWER],
    ['a 500', 500, BROKEN, BROKEN.detail],
    ['a 429', 429, TOO_MANY, TOO_MANY.detail],
  ])('shows the failure of a repeat that gets %s, and asks no more by itself', async (_, code, body, sentence) => {
    const { screen } = await stillRunning();
    pass(screen);

    sent(screen).flush(body, { status: code, statusText: 'Failed' });
    screen.harness.detectChanges();

    expect(alert(screen)).toEqual([sentence]);
    expect(actions(screen)).toEqual(['Try again']);
    pass(screen, 90_000);
    screen.http.expectNone(URL);
  });

  it('cancels the request when the screen is left, and says on the next one that its end is not known', async () => {
    const screen = await confirming();
    tap(screen, 'Confirm the rental');
    const request = sent(screen);

    await screen.harness.navigateByUrl('/registration');
    await screen.harness.navigateByUrl('/rent/confirm');
    screen.harness.detectChanges();

    expect(request.cancelled).toBe(true);
    expect(unsure(screen)).toEqual([UNSURE]);
    expect(actions(screen)).toEqual(['Confirm the rental', 'Change plan or motorcycle']);
  });

  it('asks no more when the screen is left between repeats', async () => {
    const { screen } = await stillRunning();

    await screen.harness.navigateByUrl('/registration');
    screen.http.match(() => true);
    pass(screen, 90_000);

    screen.http.expectNone(URL);
  });

  it('warns on another choice, sends another key for it and forgets the first once it rents', async () => {
    const screen = await confirming();
    tap(screen, 'Confirm the rental');
    const first = lose(screen);
    await screen.harness.navigateByUrl('/rent');
    await chooseFrom(screen, 1);

    expect(screen.said('.bike .plate')).toEqual(['DEF4G56']);
    expect(unsure(screen)).toEqual([UNSURE]);
    expect(pressAndRent(screen, 'Confirm the rental')).not.toBe(first);

    expect(status(screen)).toEqual(['✓Rented. It starts tomorrow, 11 June 2030']);
    expect(unsure(screen)).toEqual([]);
  });

  it('sends the same key when the same choice is made again by the list', async () => {
    const screen = await confirming();
    tap(screen, 'Confirm the rental');
    const first = lose(screen);
    await screen.harness.navigateByUrl('/rent');
    await chooseFrom(screen);

    expect(unsure(screen)).toEqual([UNSURE]);
    expect(pressAndRent(screen, 'Confirm the rental')).toBe(first);
    expect(status(screen)).toEqual([STARTS_ON]);
  });

  it('does not say that someone else rented the motorcycle while an end is not known', async () => {
    const screen = await confirming();
    tap(screen, 'Confirm the rental');
    lose(screen);
    await screen.harness.navigateByUrl('/rent');
    await chooseFrom(screen, 0, 1);

    confirmAndRefuse(screen, TAKEN);

    expect(alert(screen)).toEqual([TAKEN.detail]);
    expect(advice(screen)).toEqual(['Nothing was charged.']);
    expect(unsure(screen)).toEqual([UNSURE]);
  });

  it('gets the refusal of a lost first request with the same key, and then sends a new one', async () => {
    const screen = await confirming();
    tap(screen, 'Confirm the rental');
    const first = lose(screen);

    tap(screen, 'Try again');
    expect(refused(screen, BUSY)).toBe(first);
    expect(unsure(screen)).toEqual([]);
    tap(screen, 'Try again');

    expect(keyOf(sent(screen))).not.toBe(first);
  });
});

describe('rent, a token that ends before the confirmation', () => {
  async function signedInAs(renewal: FakeProvider['renewal'], beforeTheAnswer: () => unknown = () => undefined) {
    const provider = new FakeProvider();
    provider.completion = DRIVER;
    provider.renewal = renewal;
    const screen = await openedAt('/rent', provider);
    await chooseFrom(screen);
    tap(screen, 'Confirm the rental');
    const request = sent(screen);
    beforeTheAnswer();
    request.flush(null, { status: 401, statusText: 'Unauthorized' });
    // the renewal is a promise that the stability of the screen does not wait for
    await new Promise((done) => setTimeout(done));
    await screen.harness.fixture.whenStable();
    screen.harness.detectChanges();
    return { screen, key: keyOf(request) };
  }

  it('renews it and rents at the first press', async () => {
    const { screen, key } = await signedInAs(tokensOf('Driver One', ['driver'], 2));

    const repeat = sent(screen);
    repeat.flush(ok(RENTAL), { status: 201, statusText: 'Created' });
    screen.harness.detectChanges();

    expect(keyOf(repeat)).toBe(key);
    expect(status(screen)).toEqual(['✓Rented. It starts tomorrow, 11 June 2030']);
  });

  it('leads to the sign-in when it cannot be renewed', async () => {
    const { screen } = await signedInAs('refused');

    expect(url()).toBe('/signin/ended');
    screen.http.expectNone(URL);
  });

  it('says nothing of how the request ended while it leads away after a 401', async () => {
    const stays = () => vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const { screen } = await signedInAs('refused', stays);

    expect(status(screen)).toEqual(['Renting']);
    expect(alert(screen)).toEqual([]);
    expect(unsure(screen)).toEqual([]);
  });

  it('leads who lost the role to the refusal of the application', async () => {
    const screen = await confirming();

    tap(screen, 'Confirm the rental');
    sent(screen).flush(null, { status: 403, statusText: 'Forbidden' });
    await screen.harness.fixture.whenStable();

    expect(url()).toBe('/signin/forbidden');
  });
});
