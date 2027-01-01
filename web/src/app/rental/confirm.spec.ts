import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { Rental } from '../api/api-client';
import { ok, pageOf } from '../motorcycles/testing';
import { openedAsDriver } from '../registration/testing';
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
