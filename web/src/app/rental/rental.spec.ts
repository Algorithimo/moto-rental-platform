import { TestBed } from '@angular/core/testing';

import { ACTIVE, COMPLETED } from '../api/testing';
import { ok } from '../motorcycles/testing';
import { openedAsDriver } from '../registration/testing';
import { RETURNED } from './testing';

/** Node runs the tests; no types of it are installed for one line. */
declare const process: { env: Record<string, string | undefined> };

const urlOf = (id: string) => `http://api.test/api/rentals/${id}`;

type Screen = Awaited<ReturnType<typeof openedAsDriver>>;

async function read(rental: typeof ACTIVE | typeof COMPLETED | typeof RETURNED = ACTIVE) {
  const screen = await openedAsDriver(`/rentals/${rental.id}`);
  screen.http.expectOne(urlOf(rental.id)).flush(ok(rental));
  screen.harness.detectChanges();
  return screen;
}

const facts = (screen: Screen) => screen.all('.facts > div').map((row) => row.textContent!.trim());
const actions = (screen: Screen) => screen.all('.actions > *').map((action) => [action.textContent!.trim(), action.getAttribute('href')]);

describe('one rental', () => {
  afterEach(() => vi.useRealTimers());

  it('UT-074 says that the rental is being loaded', async () => {
    const screen = await openedAsDriver(`/rentals/${ACTIVE.id}`);

    expect(screen.said('h1')).toEqual(['Your rental']);
    expect(screen.said('[role="status"]')).toEqual(['Loading the rental']);
    screen.http.expectOne(urlOf(ACTIVE.id));
  });

  it('UT-075 shows an active rental with its amounts and the way to return the motorcycle', async () => {
    const screen = await read();

    expect(screen.said('.bike .plate')).toEqual(['ABC1D23']);
    expect(screen.said('.bike p')).toEqual(['Model AActive']);
    expect(facts(screen)).toEqual(['Plan7 days', 'Starts11 June 2030', 'Expected end18 June 2030', 'A dayR$ 30.00', 'Total of the planR$ 210.00']);
    expect(actions(screen)).toEqual([['Return this motorcycle', `/rentals/${ACTIVE.id}/return`]]);
  });

  it('shows a returned rental with what was charged and no way to return it (D296)', async () => {
    const screen = await read(COMPLETED);

    expect(screen.said('.bike p')).toEqual(['Model ACompleted']);
    expect(facts(screen)).toEqual(['Plan7 days', 'Starts1 May 2030', 'Expected end8 May 2030', 'Returned8 May 2030', 'PenaltyR$ 0.00', 'Extra daysR$ 0.00', 'ChargedR$ 210.00']);
    expect(actions(screen)).toEqual([['Follow the payment', `/rentals/${COMPLETED.id}/payment`], ['Back to my rentals', '/rentals']]);
  });

  it('UT-076 shows of a returned rental the day, the penalty, the extra days and what was charged', async () => {
    const screen = await read(RETURNED);

    expect(screen.said('.bike p')).toEqual(['Model ACompleted']);
    expect(facts(screen).slice(3)).toEqual(['Returned14 June 2030', 'PenaltyR$ 24.00', 'Extra daysR$ 0.00', 'ChargedR$ 114.00']);
  });

  /** The rental read with the clock of the test, and then time enough for any question to leave. */
  async function readAndWait(rental: { id: string; paymentStatus: string | null }) {
    const screen = await openedAsDriver('/nowhere');
    vi.useFakeTimers();
    await screen.harness.navigateByUrl(`/rentals/${rental.id}`);
    screen.http.expectOne(urlOf(rental.id)).flush(ok(rental));
    screen.harness.detectChanges();
    vi.advanceTimersByTime(120_000);
    screen.harness.detectChanges();
    screen.http.expectNone(urlOf(rental.id));
    vi.useRealTimers();
    return screen;
  }

  const BACK = [['Back to my rentals', '/rentals']];

  it('UT-076 says that the payment of a returned rental is confirmed, and asks nothing again', async () => {
    const screen = await readAndWait({ ...RETURNED, paymentStatus: 'Paid' });

    expect(screen.said('.facts + .message.good[role="status"] p')).toEqual(['Payment confirmed']);
    expect(screen.all('.facts + .message.good + .actions')).toHaveLength(1);
    expect(actions(screen)).toEqual(BACK);
  });

  it('UT-076 says that the payment was refused', async () => {
    const screen = await readAndWait({ ...RETURNED, paymentStatus: 'Refused' });

    expect(screen.said('.facts + .message.bad[role="alert"] p')).toEqual(['Payment refused']);
    expect(screen.all('.facts + .message.bad + .actions')).toHaveLength(1);
    expect(actions(screen)).toEqual(BACK);
  });

  it('UT-076 says that the payment is waiting, and leads to the screen of the payment', async () => {
    const screen = await readAndWait(RETURNED);

    expect(screen.said('.facts + p.payment')).toEqual(['Waiting for payment']);
    expect(screen.all('.facts + p.payment + .actions')).toHaveLength(1);
    expect(actions(screen)).toEqual([['Follow the payment', `/rentals/${ACTIVE.id}/payment`], ...BACK]);
    expect(screen.link('Follow the payment').classList).toContain('main');

    await screen.press('Follow the payment', 'a');

    expect(screen.said('h1')).toEqual(['Payment of the rental']);
    screen.http.expectOne(urlOf(ACTIVE.id));
  });

  it('UT-076 says nothing of payment of an active rental or of one with none, only of one that has it', async () => {
    const said = (screen: Screen) => screen.said('.message, p.payment');
    for (const rental of [ACTIVE, { ...RETURNED, paymentStatus: null }]) {
      const screen = await readAndWait(rental);
      expect(said(screen)).toEqual([]);
      expect(screen.page().textContent).not.toContain('Follow the payment');
      TestBed.resetTestingModule();
    }

    const screen = await readAndWait({ ...RETURNED, paymentStatus: 'Paid' });

    expect(said(screen)).toEqual(['✓Payment confirmed']);
  });

  it('shows no identifier', async () => {
    const screen = await read();

    for (const id of [ACTIVE.id, ACTIVE.motorcycleId, ACTIVE.driverId]) {
      expect(screen.page().textContent).not.toContain(id);
    }
  });

  async function notFound(status: number, body: object) {
    const screen = await openedAsDriver('/rentals/abc');

    screen.http.expectOne(urlOf('abc')).flush(body, { status, statusText: 'Refused' });
    screen.harness.detectChanges();

    expect(screen.said('[role="alert"] p')).toEqual(['Rental not found']);
    expect(actions(screen)).toEqual([['See my rentals', '/rentals']]);
  }

  it('UT-077 says that the rental was not found, and leads to the rentals', () => notFound(404, { title: 'Not Found', status: 404, detail: 'Rental not found' }));

  it('says the same of an address whose text is not an id', () => notFound(400, { title: 'Bad Request', status: 400, errors: { id: ['Must be an id in the format 3fa85f64-5717-4562-b3fc-2c963f66afa6'] } }));

  it('UT-078 shows the sentence of the API after another failure, and reads again', async () => {
    const screen = await openedAsDriver(`/rentals/${ACTIVE.id}`);

    screen.http.expectOne(urlOf(ACTIVE.id)).flush({ detail: 'An error occurred while processing your request' }, { status: 500, statusText: 'Error' });
    screen.harness.detectChanges();

    expect(screen.said('[role="alert"] p')).toEqual(['An error occurred while processing your request']);
    await screen.press('Try again');
    screen.http.expectOne(urlOf(ACTIVE.id)).flush(ok(ACTIVE));
    screen.harness.detectChanges();
    expect(screen.said('.bike .plate')).toEqual(['ABC1D23']);
  });

  it.each(['Pacific/Kiritimati', 'America/Los_Angeles'])('shows the days of the API in a browser in %s', async (zone) => {
    const before = process.env['TZ'];
    process.env['TZ'] = zone;
    try {
      const screen = await read();

      expect(facts(screen).slice(1, 3)).toEqual(['Starts11 June 2030', 'Expected end18 June 2030']);
    } finally {
      process.env['TZ'] = before;
    }
  });

  it('cancels its read when it is left', async () => {
    const screen = await openedAsDriver(`/rentals/${ACTIVE.id}`);
    const request = screen.http.expectOne(urlOf(ACTIVE.id));

    await screen.harness.navigateByUrl('/rent');

    expect(request.cancelled).toBe(true);
  });
});
