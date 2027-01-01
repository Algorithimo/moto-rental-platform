import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { Driver, Rental } from '../api/api-client';
import { ok, pageOf } from '../motorcycles/testing';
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
