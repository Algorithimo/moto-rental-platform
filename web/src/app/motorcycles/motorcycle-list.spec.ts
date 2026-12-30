import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { Motorcycle, Page } from '../api/api-client';
import { API, FLEET, ok, openedAt, pageOf, REGISTERED } from './testing';

const FAILED = { detail: 'An error occurred while processing your request' };

/** The screen with the first page of the fleet already read. */
async function fleetRead() {
  const screen = await openedAt('/motorcycles');
  screen.http.expectOne(`${API}?page=1`).flush(ok(pageOf(FLEET.slice(0, 5), 1, 7)));
  screen.harness.detectChanges();
  return screen;
}

/** The fleet after the registration, in the order of the plates: the new one is the seventh. */
const ALL = [...FLEET, REGISTERED].sort((a, b) => (a.plate < b.plate ? -1 : 1));
type Screen = Awaited<ReturnType<typeof openedAt>>;

/** From the form to the list: the four fields typed, and the API answering 201. */
async function registered(screen: Screen, motorcycle = REGISTERED) {
  for (const [label, value] of [['Identifier', motorcycle.identifier], ['Year', `${motorcycle.year}`], ['Model', motorcycle.model], ['Plate', motorcycle.plate]]) {
    screen.input(label).value = value;
  }
  await screen.press('Register');
  screen.http.expectOne(API).flush(ok(motorcycle), { status: 201, statusText: 'Created' });
  await screen.harness.fixture.whenStable();
  screen.harness.detectChanges();
}

/** Answers the read of one page. */
function read(screen: Screen, page: number, answer: Page<Motorcycle>) {
  screen.http.expectOne(`${API}?page=${page}`).flush(ok(answer));
  screen.harness.detectChanges();
}

describe('the fleet', () => {
  it('UT-009 says that the motorcycles are being loaded', async () => {
    const screen = await openedAt('/motorcycles');

    expect(screen.said('[role="status"]')).toEqual(['Loading the motorcycles']);
    screen.http.expectOne(`${API}?page=1`);
  });

  it('UT-010 shows the first page of the fleet, in the order of the plates', async () => {
    const screen = await openedAt('/motorcycles');

    screen.http.expectOne(`${API}?page=1`).flush(ok(pageOf(FLEET.slice(0, 5), 1, 7)));
    screen.harness.detectChanges();

    expect(screen.said('th')).toEqual(['Plate', 'Identifier', 'Year', 'Model']);
    expect(screen.all('tbody tr').map((row) => [...row.children].map((cell) => cell.textContent?.trim()))).toEqual([
      ['ABC1D23', 'MOTO-001', '2030', 'Model A'],
      ['BRA2E19', 'MOTO-003', '2029', 'Model B'],
      ['DEF4G56', 'MOTO-004', '2028', 'Model A'],
      ['GHI7J89', 'MOTO-005', '2029', 'Model B'],
      ['JKL1234', 'MOTO-006', '2024', 'Model C'],
    ]);
    expect(screen.said('nav[aria-label="Pages"] p')).toEqual(['Page 1 of 2, 7 motorcycles']);
    expect(screen.button('Previous').disabled).toBe(true);
    expect(screen.button('Next').disabled).toBe(false);
    expect(screen.link('Register a motorcycle').getAttribute('href')).toBe('/motorcycles/new');
    expect(screen.said('[role="status"]')).toEqual([]);
  });

  it('UT-011 shows the second page and goes back', async () => {
    const screen = await fleetRead();

    await screen.press('Next');
    screen.http.expectOne(`${API}?page=2`).flush(ok(pageOf(FLEET.slice(5), 2, 7)));
    screen.harness.detectChanges();

    expect(screen.said('tbody .plate')).toEqual(['MNO5P67', 'XYZ9K87']);
    expect(screen.said('nav[aria-label="Pages"] p')).toEqual(['Page 2 of 2, 7 motorcycles']);
    expect(screen.button('Next').disabled).toBe(true);

    await screen.press('Previous');
    screen.http.expectOne(`${API}?page=1`).flush(ok(pageOf(FLEET.slice(0, 5), 1, 7)));
    screen.harness.detectChanges();
    expect(screen.said('nav[aria-label="Pages"] p')).toEqual(['Page 1 of 2, 7 motorcycles']);
  });

  it('UT-012 shows only what the search finds, and clears it', async () => {
    const screen = await fleetRead();

    screen.input('Part of the plate').value = 'abc';
    await screen.press('Search');
    screen.http.expectOne(`${API}?page=1&plate=abc`).flush(ok(pageOf(FLEET.slice(0, 1))));
    screen.harness.detectChanges();

    expect(screen.said('tbody .plate')).toEqual(['ABC1D23']);
    expect(screen.said('.pager p')).toEqual(['1 motorcycle']);
    expect(screen.input('Part of the plate').value).toBe('abc');

    await screen.press('Clear the search');
    screen.http.expectOne(`${API}?page=1`).flush(ok(pageOf(FLEET.slice(0, 5), 1, 7)));
    screen.harness.detectChanges();

    expect(screen.said('.pager p')).toEqual(['Page 1 of 2, 7 motorcycles']);
    expect(screen.input('Part of the plate').value).toBe('');
    expect(screen.all('button').map((button) => button.textContent?.trim())).not.toContain('Clear the search');
  });

  it('UT-013 says that no motorcycle is registered yet', async () => {
    const screen = await openedAt('/motorcycles');

    screen.http.expectOne(`${API}?page=1`).flush(ok(pageOf([])));
    screen.harness.detectChanges();

    expect(screen.said('.nothing p')).toEqual(['No motorcycle registered yet']);
    expect(screen.all('table, .pager')).toEqual([]);
  });

  it('UT-014 says that no plate has what was searched, and brings the whole list back', async () => {
    const screen = await fleetRead();
    screen.input('Part of the plate').value = 'zzz';
    await screen.press('Search');
    screen.http.expectOne(`${API}?page=1&plate=zzz`).flush(ok(pageOf([])));
    screen.harness.detectChanges();

    expect(screen.said('.nothing p')).toEqual(['No plate has “zzz”']);

    await screen.press('Clear the search');
    screen.http.expectOne(`${API}?page=1`).flush(ok(pageOf(FLEET.slice(0, 5), 1, 7)));
    screen.harness.detectChanges();
    expect(screen.said('tbody .plate')).toHaveLength(5);
  });

  it('UT-015 shows the error of the API and reads the list again', async () => {
    const screen = await openedAt('/motorcycles');

    screen.http.expectOne(`${API}?page=1`).flush(FAILED, { status: 500, statusText: 'Server Error' });
    screen.harness.detectChanges();

    expect(screen.said('[role="alert"] p')).toEqual(['An error occurred while processing your request']);
    expect(screen.said('[role="status"]')).toEqual([]);

    await screen.press('Try again');
    expect(screen.said('[role="status"]')).toEqual(['Loading the motorcycles']);
    screen.http.expectOne(`${API}?page=1`).flush(ok(pageOf(FLEET.slice(0, 5), 1, 7)));
    screen.harness.detectChanges();
    expect(screen.said('[role="alert"]')).toEqual([]);
    expect(screen.said('tbody .plate')).toHaveLength(5);
  });

  it('the search ignores the spaces around it, and a blank one brings the whole list', async () => {
    const screen = await fleetRead();

    screen.input('Part of the plate').value = ' abc ';
    await screen.press('Search');
    screen.http.expectOne(`${API}?page=1&plate=abc`);

    screen.input('Part of the plate').value = '   ';
    await screen.press('Search');
    screen.http.expectOne(`${API}?page=1`);
  });

  it('a search with more than one page keeps the filter', async () => {
    const screen = await fleetRead();
    screen.input('Part of the plate').value = 'a';
    await screen.press('Search');
    screen.http.expectOne(`${API}?page=1&plate=a`).flush(ok(pageOf(FLEET.slice(0, 5), 1, 7)));
    screen.harness.detectChanges();

    await screen.press('Next');
    screen.http.expectOne(`${API}?page=2&plate=a`).flush(ok(pageOf(FLEET.slice(5), 2, 7)));
    screen.harness.detectChanges();

    expect(screen.said('.pager p')).toEqual(['Page 2 of 2, 7 motorcycles']);
    expect(screen.button('Clear the search')).toBeDefined();
  });

  it('only the last thing asked for is shown', async () => {
    const screen = await openedAt('/motorcycles');
    const first = screen.http.expectOne(`${API}?page=1`);

    screen.input('Part of the plate').value = 'abc';
    await screen.press('Search');
    screen.http.expectOne(`${API}?page=1&plate=abc`).flush(ok(pageOf(FLEET.slice(0, 1))));
    screen.harness.detectChanges();

    expect(first.cancelled).toBe(true);
    expect(screen.said('tbody .plate')).toEqual(['ABC1D23']);
  });

  it.each(['Next', 'Previous'])('a page that no longer exists, asked by "%s", gives the last one that does', async (which) => {
    const screen = await fleetRead();
    const turn = async (name: string, page: number) => {
      await screen.press(name);
      screen.http.expectOne(`${API}?page=${page}`).flush(ok(pageOf(FLEET.slice(5), page, 11)));
      screen.harness.detectChanges();
    };
    if (which === 'Previous') {
      await turn('Next', 2);
      await turn('Next', 3);
    }

    // other people removed motorcycles until 5 are left: page 1 is all there is
    await screen.press(which);
    screen.http.expectOne(`${API}?page=2`).flush(ok(pageOf([], 2, 5)));
    screen.harness.detectChanges();
    screen.http.expectOne(`${API}?page=1`).flush(ok(pageOf(FLEET.slice(0, 5), 1, 5)));
    screen.harness.detectChanges();

    expect(screen.said('.pager p')).toEqual(['Page 1 of 1, 5 motorcycles']);
  });

  it('a search that the API refuses shows its sentence, with the search as typed', async () => {
    const screen = await fleetRead();
    screen.input('Part of the plate').value = 'a%';
    await screen.press('Search');

    screen.http
      .expectOne(`${API}?page=1&plate=a%25`)
      .flush({ errors: { plate: ['The plate has a character that is not accepted'] } }, { status: 400, statusText: 'Bad Request' });
    screen.harness.detectChanges();

    expect(screen.said('[role="alert"] p')).toEqual(['The plate has a character that is not accepted']);
    expect(screen.input('Part of the plate').value).toBe('a%');
  });

  it('too many requests are told with the sentence of the API', async () => {
    const screen = await openedAt('/motorcycles');

    screen.http
      .expectOne(`${API}?page=1`)
      .flush({ detail: 'Too many requests. Try again in 20 seconds' }, { status: 429, statusText: 'Too Many Requests' });
    screen.harness.detectChanges();

    expect(screen.said('[role="alert"] p')).toEqual(['Too many requests. Try again in 20 seconds']);
    expect(screen.button('Try again')).toBeDefined();
  });

  it('a list that gets no answer is the screen of an error, and is read again', async () => {
    const screen = await openedAt('/motorcycles');

    screen.http.expectOne(`${API}?page=1`).error(new ProgressEvent('error'));
    screen.harness.detectChanges();

    expect(screen.said('[role="alert"] p')).toEqual(['An error occurred while processing your request']);
    await screen.press('Try again');
    screen.http.expectOne(`${API}?page=1`);
  });

  it('UT-016 shows the new motorcycle in its page, marked, with the way to the notifications', async () => {
    const screen = await openedAt('/motorcycles/new');
    await registered(screen);

    // said at once, while the page of the new one is looked for
    expect(screen.said('.good p')).toEqual(['Motorcycle PQR2S34 registered. See the notifications']);
    read(screen, 1, pageOf(ALL.slice(0, 5), 1, 8));
    read(screen, 2, pageOf(ALL.slice(5), 2, 8));

    expect(screen.said('tbody tr.new .plate')).toEqual(['PQR2S34']);
    expect(screen.said('.pager p')).toEqual(['Page 2 of 2, 8 motorcycles']);
    screen.http.verify();

    await screen.press('See the notifications', 'a');
    expect(TestBed.inject(Router).url).toBe('/notifications');
  });

  /** 200 motorcycles, 5 in a page, in the order of the plates. */
  const MANY = Array.from({ length: 200 }, (_, i) => ({ ...REGISTERED, id: `${i}`, plate: `ABC${1000 + i}` }));
  /** Answers each page that is asked for, and tells which were. */
  const answerAll = (screen: Screen, all: Motorcycle[]) => {
    const asked: number[] = [];
    for (let requests = screen.http.match(() => true); requests.length; requests = screen.http.match(() => true)) {
      const page = Number(requests[0].request.params.get('page'));
      asked.push(page);
      requests[0].flush(ok(pageOf(all.slice((page - 1) * 5, page * 5), page, all.length)));
      screen.harness.detectChanges();
    }
    return asked;
  };

  it.each([0, 4, 5, 99, 100, 133, 199])('finds the new motorcycle among 200 in at most 7 reads: the one of place %i', async (place) => {
    const screen = await openedAt('/motorcycles/new');
    await registered(screen, MANY[place]);

    const asked = answerAll(screen, MANY);

    expect(asked.length).toBeLessThanOrEqual(7);
    expect(screen.said('tbody tr.new .plate')).toEqual([MANY[place].plate]);
  });

  it('a new motorcycle that is gone ends the search, with its place shown and nothing marked', async () => {
    const screen = await openedAt('/motorcycles/new');
    await registered(screen);
    const without = [...MANY.slice(0, 7), ...FLEET];

    const asked = answerAll(screen, without.sort((a, b) => (a.plate < b.plate ? -1 : 1)));

    expect(asked.length).toBeLessThanOrEqual(3);
    expect(screen.all('tbody tr')).not.toHaveLength(0);
    expect(screen.all('tbody tr.new')).toEqual([]);
    expect(screen.said('.good p')).toEqual(['Motorcycle PQR2S34 registered. See the notifications']);
  });

  it.each(['a 500', 'no answer'])('keeps the registration said when the list fails with %s, and looks for the page again', async (failure) => {
    const screen = await openedAt('/motorcycles/new');
    await registered(screen);
    const request = screen.http.expectOne(`${API}?page=1`);
    if (failure === 'a 500') {
      request.flush(FAILED, { status: 500, statusText: 'Server Error' });
    } else {
      request.error(new ProgressEvent('error'));
    }
    screen.harness.detectChanges();

    expect(screen.said('.good p')).toEqual(['Motorcycle PQR2S34 registered. See the notifications']);
    expect(screen.said('[role="alert"] p')).toEqual(['An error occurred while processing your request']);

    await screen.press('Try again');
    read(screen, 1, pageOf(ALL.slice(0, 5), 1, 8));
    read(screen, 2, pageOf(ALL.slice(5), 2, 8));
    expect(screen.said('tbody tr.new .plate')).toEqual(['PQR2S34']);
    // nothing is registered again
    screen.http.verify();
  });

  /** The registration done and its page on the screen. */
  async function foundAfterRegistration() {
    const screen = await openedAt('/motorcycles/new');
    await registered(screen);
    read(screen, 1, pageOf(ALL.slice(0, 5), 1, 8));
    read(screen, 2, pageOf(ALL.slice(5), 2, 8));
    return screen;
  }

  it.each(['Previous', 'Search'])('says the registration once: not after "%s"', async (action) => {
    const screen = await foundAfterRegistration();

    await screen.press(action);
    read(screen, 1, pageOf(ALL.slice(0, 5), 1, 8));

    expect(screen.all('.good')).toEqual([]);
    expect(screen.all('tr.new')).toEqual([]);
    screen.http.verify();
  });

  it('says the registration once: not to who leaves and comes back with Back', async () => {
    const screen = await foundAfterRegistration();
    await screen.press('See the notifications', 'a');
    screen.http.match(() => true);

    // the router of a test does not listen to Back by itself
    TestBed.inject(Router).setUpLocationChangeListener();
    TestBed.inject(Location).back();
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe('/motorcycles'));
    screen.harness.detectChanges();
    read(screen, 1, pageOf(ALL.slice(0, 5), 1, 8));

    expect(screen.all('.good')).toEqual([]);
    expect(screen.all('tr.new')).toEqual([]);
    screen.http.verify();
  });

  it('cancels the search for the page when the person searches meanwhile', async () => {
    const screen = await openedAt('/motorcycles/new');
    await registered(screen);
    const looking = screen.http.expectOne(`${API}?page=1`);

    await screen.press('Search');

    expect(looking.cancelled).toBe(true);
    read(screen, 1, pageOf(ALL.slice(0, 5), 1, 8));
    expect(screen.all('.good')).toEqual([]);
    screen.http.verify();
  });

  it('"Try again" asks again for the page and the search that failed', async () => {
    const screen = await fleetRead();
    screen.input('Part of the plate').value = 'a';
    await screen.press('Search');
    screen.http.expectOne(`${API}?page=1&plate=a`).flush(ok(pageOf(FLEET.slice(0, 5), 1, 7)));
    screen.harness.detectChanges();
    await screen.press('Next');
    screen.http.expectOne(`${API}?page=2&plate=a`).flush(FAILED, { status: 500, statusText: 'Server Error' });
    screen.harness.detectChanges();

    await screen.press('Try again');

    screen.http.expectOne(`${API}?page=2&plate=a`).flush(ok(pageOf(FLEET.slice(5), 2, 7)));
    screen.harness.detectChanges();
    expect(screen.said('.pager p')).toEqual(['Page 2 of 2, 7 motorcycles']);
  });
});
