import { Notification, Page } from '../api/api-client';
import { API as MOTORCYCLES, ok, openedAt, REGISTERED } from '../motorcycles/testing';

const API = 'http://api.test/api/admin/notifications';
type Screen = Awaited<ReturnType<typeof openedAt>>;

/**
 * The two of the prototype, newest first, in the form of an answer of the running API: ids, fractions of a second and "Z".
 * The instants are the ones that the prototype shows in the zone of the tests.
 */
const STORED: Notification[] = [
  { id: '3167181f-4e7c-4014-a4d3-568125293105', motorcycleId: '1bd8f193-a904-4eeb-a05e-9905792c0c6a', year: 2024, storedAt: '2030-06-09T19:20:00.025089Z', identifier: 'MOTO-007', model: 'Model C', plate: 'MNO5P67' },
  { id: '703d06a0-a655-41a8-84ad-812a9fa15cff', motorcycleId: 'b2835ad7-3379-4d1e-b2ff-15fd81b9ad70', year: 2024, storedAt: '2030-06-07T12:05:00.012167Z', identifier: 'MOTO-006', model: 'Model C', plate: 'JKL1234' },
];

/** A page as the API answers it, with its size of 20. */
const pageOf = (items: Notification[], page = 1, total = items.length): Page<Notification> => ({ items, page, pageSize: 20, total });

/** Answers the read of one page. */
function read(screen: Screen, page: number, answer: Page<Notification>) {
  screen.http.expectOne(`${API}?page=${page}`).flush(ok(answer));
  screen.harness.detectChanges();
}

const rows = (screen: Screen) => screen.all('tbody tr').map((row) => [...row.children].map((cell) => cell.textContent?.trim()));

describe('the notifications', () => {
  // UTC-3 all year: what is shown does not depend on the machine
  beforeEach(() => vi.stubEnv('TZ', 'America/Sao_Paulo'));
  afterEach(() => vi.unstubAllEnvs());

  it('UT-022 says that the notifications are being loaded', async () => {
    const screen = await openedAt('/notifications');

    expect(screen.said('h1')).toEqual(['Notifications']);
    expect(screen.said('[role="status"]')).toEqual(['Loading the notifications']);
    screen.http.expectOne(`${API}?page=1`);
  });

  it('UT-023 shows when each was stored, plate, identifier, model and year, newest first', async () => {
    const screen = await openedAt('/motorcycles/new');
    for (const [label, value] of [['Identifier', REGISTERED.identifier], ['Year', `${REGISTERED.year}`], ['Model', REGISTERED.model], ['Plate', REGISTERED.plate]]) {
      screen.input(label).value = value;
    }
    await screen.press('Register');
    screen.http.expectOne(MOTORCYCLES).flush(ok(REGISTERED), { status: 201, statusText: 'Created' });
    await screen.harness.fixture.whenStable();
    screen.harness.detectChanges();

    await screen.press('See the notifications', 'a');
    read(screen, 1, pageOf(STORED));

    expect(screen.said('caption')).toEqual(['Newest first']);
    expect(screen.said('th')).toEqual(['Stored at', 'Plate', 'Identifier', 'Model', 'Year']);
    expect(rows(screen)).toEqual([
      ['9 June 2030, 16:20', 'MNO5P67', 'MOTO-007', 'Model C', '2024'],
      ['7 June 2030, 09:05', 'JKL1234', 'MOTO-006', 'Model C', '2024'],
    ]);
    expect(screen.said('tbody .plate')).toEqual(['MNO5P67', 'JKL1234']);
    expect(screen.said('nav[aria-label="Pages"] p')).toEqual(['Page 1 of 1, 2 notifications']);
    expect(screen.said('[role="status"]')).toEqual([]);
  });
  it('UT-025 says that no notification is stored yet, with the way to register a motorcycle', async () => {
    const screen = await openedAt('/notifications');

    read(screen, 1, pageOf([]));

    expect(screen.said('.nothing p')).toEqual(['No notification yet. One is stored when a motorcycle of 2024 is registered']);
    expect(screen.link('Register a motorcycle').getAttribute('href')).toBe('/motorcycles/new');
    // the empty list says it in its own sentence, so the one under the heading is not repeated
    expect(screen.said('h1 + p')).toEqual([]);
    expect(screen.all('table, .pager')).toEqual([]);
  });
  it('UT-027 shows the error of the API and reads the list again', async () => {
    const screen = await openedAt('/notifications');

    screen.http.expectOne(`${API}?page=1`).flush({ detail: 'An error occurred while processing your request' }, { status: 500, statusText: 'Server Error' });
    screen.harness.detectChanges();

    expect(screen.said('[role="alert"] p')).toEqual(['An error occurred while processing your request']);
    expect(screen.said('[role="status"]')).toEqual([]);

    await screen.press('Try again');
    expect(screen.said('[role="status"]')).toEqual(['Loading the notifications']);
    read(screen, 1, pageOf(STORED));
    expect(screen.said('[role="alert"]')).toEqual([]);
    expect(screen.said('tbody .plate')).toHaveLength(2);
  });

  it('a list that gets no answer says the general sentence, and is read again', async () => {
    const screen = await openedAt('/notifications');

    screen.http.expectOne(`${API}?page=1`).error(new ProgressEvent('error'));
    screen.harness.detectChanges();

    expect(screen.said('[role="alert"] p')).toEqual(['An error occurred while processing your request']);
    await screen.press('Try again');
    screen.http.expectOne(`${API}?page=1`);
  });
  it('"Try again" asks again for the page that failed', async () => {
    const screen = await openedAt('/notifications');
    read(screen, 1, pageOf(STORED, 1, 22));
    await screen.press('Next');
    screen.http.expectOne(`${API}?page=2`).flush('', { status: 500, statusText: 'Internal Server Error' });
    screen.harness.detectChanges();

    await screen.press('Try again');

    screen.http.expectOne(`${API}?page=2`);
  });

  it('shows 20 in a page, and turns the pages', async () => {
    const many = Array.from({ length: 22 }, (_, i) => ({ ...STORED[0], id: `${i}`, plate: `ABC${1000 + i}` }));
    const screen = await openedAt('/notifications');
    read(screen, 1, pageOf(many.slice(0, 20), 1, 22));

    expect(screen.said('nav[aria-label="Pages"] p')).toEqual(['Page 1 of 2, 22 notifications']);
    expect(screen.button('Previous').disabled).toBe(true);
    expect(screen.button('Next').disabled).toBe(false);

    await screen.press('Next');
    expect(screen.said('[role="status"]')).toEqual(['Loading the notifications']);
    read(screen, 2, pageOf(many.slice(20), 2, 22));

    expect(screen.said('tbody .plate')).toEqual(['ABC1020', 'ABC1021']);
    expect(screen.said('nav[aria-label="Pages"] p')).toEqual(['Page 2 of 2, 22 notifications']);
    expect(screen.button('Next').disabled).toBe(true);

    await screen.press('Previous');
    read(screen, 1, pageOf(many.slice(0, 20), 1, 22));
    expect(screen.said('nav[aria-label="Pages"] p')).toEqual(['Page 1 of 2, 22 notifications']);
  });

  it('counts one notification in the singular', async () => {
    const screen = await openedAt('/notifications');

    read(screen, 1, pageOf(STORED.slice(0, 1)));

    expect(screen.said('nav[aria-label="Pages"] p')).toEqual(['Page 1 of 1, 1 notification']);
  });
  it('says "Not available" for what the event kept cannot tell', async () => {
    const screen = await openedAt('/notifications');

    read(screen, 1, pageOf([{ ...STORED[0], identifier: null, model: null, plate: null }]));

    expect(rows(screen)).toEqual([['9 June 2030, 16:20', 'Not available', 'Not available', 'Not available', '2024']]);
    expect(screen.all('tbody .plate')).toEqual([]);
  });
  it('cancels the read when the screen is left', async () => {
    const screen = await openedAt('/notifications');
    const request = screen.http.expectOne(`${API}?page=1`);

    await screen.press('Motorcycles', 'a');

    expect(request.cancelled).toBe(true);
  });
});
