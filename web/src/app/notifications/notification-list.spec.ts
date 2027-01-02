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

const NEW: Notification = { id: 'a1f0c3d2-0000-4000-8000-000000000001', motorcycleId: 'a1f0c3d2-0000-4000-8000-000000000002', year: 2024, storedAt: '2030-06-10T12:00:00.000000Z', identifier: 'MOTO-2024', model: 'Model A', plate: 'PQR2S34' };
const NEWER: Notification = { ...NEW, id: 'a1f0c3d2-0000-4000-8000-000000000003', plate: 'STU3V45' };
const STOPPED = 'Live updates stopped. Reconnecting';
const PAGE_1 = `${API}?page=1`;

const added = (screen: Screen) => screen.said('.message.good[role="status"] p');
const bad = (screen: Screen) => screen.said('.message.bad[role="alert"] p');
const plates = (screen: Screen) => screen.said('tbody .plate');

/** The screen with its first read answered, opened from another one with the clock of the test. */
async function watching(first: Page<Notification> = pageOf(STORED)) {
  const screen = await openedAt('/nowhere');
  vi.useFakeTimers();
  await screen.harness.navigateByUrl('/notifications');
  read(screen, 1, first);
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

function brings(screen: Screen, page: Page<Notification>) {
  question(screen, `${API}?page=${page.page}`).flush(ok(page));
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

describe('the notifications that are asked again', () => {
  beforeEach(() => vi.stubEnv('TZ', 'America/Sao_Paulo'));
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllEnvs();
  });

  it('UT-024 puts the new one on top and says how many came since the read of the person', async () => {
    const screen = await watching();
    brings(screen, pageOf(STORED));
    expect(added(screen)).toEqual([]);
    const row = screen.all('tbody tr')[0];

    const request = question(screen);
    expect(screen.all('.message')).toEqual([]);
    request.flush(ok(pageOf([NEW, ...STORED])));
    screen.harness.detectChanges();

    expect(added(screen)).toEqual(['1 new notification']);
    expect(screen.all('h1 + p + .message.good + table')).toHaveLength(1);
    expect(plates(screen)).toEqual(['PQR2S34', 'MNO5P67', 'JKL1234']);
    expect(screen.all('tbody tr')[1]).toBe(row);

    brings(screen, pageOf([NEWER, NEW, ...STORED]));
    expect(added(screen)).toEqual(['2 new notifications']);
    expect(plates(screen)).toEqual(['STU3V45', 'PQR2S34', 'MNO5P67', 'JKL1234']);
  });

  it('UT-024 takes the sentence away with another page, and counts from that read', async () => {
    const screen = await watching(pageOf(STORED, 1, 22));
    brings(screen, pageOf([NEW, ...STORED], 1, 23));
    expect(added(screen)).toEqual(['1 new notification']);

    tap(screen, 'Next');
    read(screen, 2, pageOf(STORED, 2, 23));

    expect(added(screen)).toEqual([]);
    brings(screen, pageOf(STORED, 2, 23));
    expect(added(screen)).toEqual([]);
    brings(screen, pageOf(STORED, 2, 24));
    expect(added(screen)).toEqual(['1 new notification']);
  });

  it('UT-024 shows the first one of an empty list', async () => {
    const screen = await watching(pageOf([]));

    brings(screen, pageOf([NEW]));

    expect(added(screen)).toEqual(['1 new notification']);
    expect(plates(screen)).toEqual(['PQR2S34']);
    expect(screen.all('.nothing')).toEqual([]);
  });

  it('UT-026 keeps the list and says that the updates stopped, until a question is answered with the list of now', async () => {
    const screen = await watching();

    question(screen).error(new ProgressEvent('error'));
    screen.harness.detectChanges();
    expect(bad(screen)).toEqual([STOPPED]);
    expect(screen.all('h1 + p + .message.bad + table')).toHaveLength(1);
    expect(plates(screen)).toEqual(['MNO5P67', 'JKL1234']);

    question(screen).flush({ detail: 'An error occurred while processing your request' }, { status: 500, statusText: 'Server Error' });
    screen.harness.detectChanges();
    expect(bad(screen)).toEqual([STOPPED]);

    brings(screen, pageOf([NEW, ...STORED]));
    expect(bad(screen)).toEqual([]);
    expect(plates(screen)).toEqual(['PQR2S34', 'MNO5P67', 'JKL1234']);
    expect(added(screen)).toEqual(['1 new notification']);
  });

  it('UT-026 says it over the empty list too', async () => {
    const screen = await watching(pageOf([]));

    question(screen).error(new ProgressEvent('error'));
    screen.harness.detectChanges();

    expect(bad(screen)).toEqual([STOPPED]);
    expect(screen.all('.message.bad + .nothing')).toHaveLength(1);
    brings(screen, pageOf([]));
    expect(bad(screen)).toEqual([]);
    expect(added(screen)).toEqual([]);
  });

  it('cancels the question under way when the page is turned, and asks then for the new one', async () => {
    const screen = await watching(pageOf(STORED, 1, 22));
    const request = question(screen);

    tap(screen, 'Next');

    expect(request.cancelled).toBe(true);
    read(screen, 2, pageOf(STORED, 2, 22));
    question(screen, `${API}?page=2`);
    screen.http.expectNone(PAGE_1);
  });

  it('asks no more when it is left between two questions', async () => {
    const screen = await watching();
    brings(screen, pageOf(STORED));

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
    const screen = await openedAt('/nowhere');
    vi.useFakeTimers();
    await screen.harness.navigateByUrl('/notifications');
    screen.http.expectOne(PAGE_1).flush({ detail: 'An error occurred while processing your request' }, { status: 500, statusText: 'Server Error' });
    screen.harness.detectChanges();

    asksNoMore(screen);
    tap(screen, 'Try again');
    read(screen, 1, pageOf(STORED));

    question(screen);
  });
});
