import { pageOf, ok } from '../motorcycles/testing';
import { ACTIVE, COMPLETED } from '../api/testing';
import { D1, ME, openedAsDriver } from '../registration/testing';

const LIST = `http://api.test/api/rentals/driver/${D1.id}`;

type Screen = Awaited<ReturnType<typeof openedAsDriver>>;

function registered(screen: Screen) {
  screen.http.expectOne(ME).flush(ok(D1));
  screen.harness.detectChanges();
}

function answer(screen: Screen, page = pageOf([ACTIVE, COMPLETED]), asked = page.page) {
  screen.http.expectOne(`${LIST}?page=${asked}`).flush(ok(page));
  screen.harness.detectChanges();
}

async function read(page = pageOf([ACTIVE, COMPLETED])) {
  const screen = await openedAsDriver('/rentals');
  registered(screen);
  answer(screen, page);
  return screen;
}

const busy = (screen: Screen) => screen.said('[role="status"]');
const facts = (screen: Screen, card: number) =>
  [...screen.all('.rental')[card].querySelectorAll('.facts > div')].map((row) => row.textContent!.trim());
const failed = (status: number) => [{ detail: 'An error occurred while processing your request' }, { status, statusText: 'Failed' }] as const;

describe('my rentals', () => {
  it('UT-070 says that the rentals are being loaded, during both reads', async () => {
    const screen = await openedAsDriver('/rentals');

    expect(screen.said('h1')).toEqual(['My rentals']);
    expect(busy(screen)).toEqual(['Loading your rentals']);
    registered(screen);
    expect(busy(screen)).toEqual(['Loading your rentals']);
    screen.http.expectOne(`${LIST}?page=1`);
  });

  it('UT-071 shows a card for each rental, in the order of the answer', async () => {
    const screen = await read();

    expect(screen.said('.rental .plate')).toEqual(['ABC1D23', 'XYZ9K87']);
    expect(screen.said('.rental .bike p')).toEqual(['Model AActive', 'Model ACompleted']);
    expect(facts(screen, 0)).toEqual(['Plan7 days', 'Starts11 June 2030', 'Expected end18 June 2030']);
    expect(facts(screen, 1)).toEqual(['Plan7 days', 'Starts1 May 2030', 'Expected end8 May 2030', 'Returned8 May 2030', 'ChargedR$ 210.00']);
    expect(screen.said('nav[aria-label="Pages"] p')).toEqual(['Page 1 of 1, 2 rentals']);
    expect(busy(screen)).toEqual([]);
  });

  it('opens each rental, the returned one too (D303)', async () => {
    const screen = await read();

    const links = screen.all('.rental a');
    expect(links.map((link) => [link.textContent!.trim(), link.getAttribute('href')])).toEqual([
      ['Open this rental', `/rentals/${ACTIVE.id}`],
      ['Open this rental', `/rentals/${COMPLETED.id}`],
    ]);
  });

  it('UT-072 says that there is no rental yet, and leads to the choice', async () => {
    const screen = await read(pageOf([], 1, 0));

    expect(screen.said('.nothing p')).toEqual(['You have no rental yet']);
    expect(screen.link('Choose a motorcycle').getAttribute('href')).toBe('/rent');
    expect(screen.all('.cards, nav[aria-label="Pages"]')).toEqual([]);
  });

  it('says who is not registered, and leads to the sign-up, with no read of rentals', async () => {
    const screen = await openedAsDriver('/rentals');

    screen.http.expectOne(ME).flush({ detail: 'Driver not found' }, { status: 404, statusText: 'Not Found' });
    screen.harness.detectChanges();

    expect(screen.said('.nothing p')).toEqual(['You are not registered as a driver yet']);
    expect(screen.link('Sign up').getAttribute('href')).toBe('/registration/sign-up');
  });

  it('turns the pages', async () => {
    const screen = await read(pageOf([ACTIVE], 1, 6));

    await screen.press('Next');
    expect(busy(screen)).toEqual(['Loading your rentals']);
    registered(screen);
    answer(screen, pageOf([COMPLETED], 2, 6));

    expect(screen.said('.rental .plate')).toEqual(['XYZ9K87']);
    expect(screen.said('nav[aria-label="Pages"] p')).toEqual(['Page 2 of 2, 6 rentals']);
  });

  it('UT-073 shows the sentence of the API when the rentals cannot be read, and reads the same page again', async () => {
    const screen = await read(pageOf([ACTIVE], 1, 6));
    await screen.press('Next');
    registered(screen);

    screen.http.expectOne(`${LIST}?page=2`).flush(...failed(500));
    screen.harness.detectChanges();

    expect(screen.said('[role="alert"] p')).toEqual(['An error occurred while processing your request']);
    await screen.press('Try again');
    registered(screen);
    answer(screen, pageOf([COMPLETED], 2, 6));
    expect(screen.said('.rental .plate')).toEqual(['XYZ9K87']);
  });

  it('shows the same when the registration cannot be read, and reads it again', async () => {
    const screen = await openedAsDriver('/rentals');

    screen.http.expectOne(ME).flush(...failed(500));
    screen.harness.detectChanges();

    expect(screen.said('[role="alert"] p')).toEqual(['An error occurred while processing your request']);
    await screen.press('Try again');
    registered(screen);
    answer(screen);
    expect(screen.all('.rental')).toHaveLength(2);
  });

  it('cancels its read when it is left', async () => {
    const screen = await openedAsDriver('/rentals');
    registered(screen);
    const request = screen.http.expectOne(`${LIST}?page=1`);

    await screen.harness.navigateByUrl('/rent');

    expect(request.cancelled).toBe(true);
  });
});
