import { API, FLEET, openedAt, pageOf } from './testing';

const FAILED = { detail: 'An error occurred while processing your request' };

/** The screen with the first page of the fleet already read. */
async function fleetRead() {
  const screen = await openedAt('/motorcycles');
  screen.http.expectOne(`${API}?page=1`).flush(pageOf(FLEET.slice(0, 5), 1, 7));
  screen.harness.detectChanges();
  return screen;
}

describe('the fleet', () => {
  it('UT-009 says that the motorcycles are being loaded', async () => {
    const screen = await openedAt('/motorcycles');

    expect(screen.said('[role="status"]')).toEqual(['Loading the motorcycles']);
    screen.http.expectOne(`${API}?page=1`);
  });

  it('UT-010 shows the first page of the fleet, in the order of the plates', async () => {
    const screen = await openedAt('/motorcycles');

    screen.http.expectOne(`${API}?page=1`).flush(pageOf(FLEET.slice(0, 5), 1, 7));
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
    screen.http.expectOne(`${API}?page=2`).flush(pageOf(FLEET.slice(5), 2, 7));
    screen.harness.detectChanges();

    expect(screen.said('tbody .plate')).toEqual(['MNO5P67', 'XYZ9K87']);
    expect(screen.said('nav[aria-label="Pages"] p')).toEqual(['Page 2 of 2, 7 motorcycles']);
    expect(screen.button('Next').disabled).toBe(true);

    await screen.press('Previous');
    screen.http.expectOne(`${API}?page=1`).flush(pageOf(FLEET.slice(0, 5), 1, 7));
    screen.harness.detectChanges();
    expect(screen.said('nav[aria-label="Pages"] p')).toEqual(['Page 1 of 2, 7 motorcycles']);
  });

  it('UT-012 shows only what the search finds, and clears it', async () => {
    const screen = await fleetRead();

    screen.input('Part of the plate').value = 'abc';
    await screen.press('Search');
    screen.http.expectOne(`${API}?page=1&plate=abc`).flush(pageOf(FLEET.slice(0, 1)));
    screen.harness.detectChanges();

    expect(screen.said('tbody .plate')).toEqual(['ABC1D23']);
    expect(screen.said('.pager p')).toEqual(['1 motorcycle']);
    expect(screen.input('Part of the plate').value).toBe('abc');

    await screen.press('Clear the search');
    screen.http.expectOne(`${API}?page=1`).flush(pageOf(FLEET.slice(0, 5), 1, 7));
    screen.harness.detectChanges();

    expect(screen.said('.pager p')).toEqual(['Page 1 of 2, 7 motorcycles']);
    expect(screen.input('Part of the plate').value).toBe('');
    expect(screen.all('button').map((button) => button.textContent?.trim())).not.toContain('Clear the search');
  });

  it('UT-013 says that no motorcycle is registered yet', async () => {
    const screen = await openedAt('/motorcycles');

    screen.http.expectOne(`${API}?page=1`).flush(pageOf([]));
    screen.harness.detectChanges();

    expect(screen.said('.nothing p')).toEqual(['No motorcycle registered yet']);
    expect(screen.all('table, .pager')).toEqual([]);
  });

  it('UT-014 says that no plate has what was searched, and brings the whole list back', async () => {
    const screen = await fleetRead();
    screen.input('Part of the plate').value = 'zzz';
    await screen.press('Search');
    screen.http.expectOne(`${API}?page=1&plate=zzz`).flush(pageOf([]));
    screen.harness.detectChanges();

    expect(screen.said('.nothing p')).toEqual(['No plate has “zzz”']);

    await screen.press('Clear the search');
    screen.http.expectOne(`${API}?page=1`).flush(pageOf(FLEET.slice(0, 5), 1, 7));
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
    screen.http.expectOne(`${API}?page=1`).flush(pageOf(FLEET.slice(0, 5), 1, 7));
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
    screen.http.expectOne(`${API}?page=1&plate=a`).flush(pageOf(FLEET.slice(0, 5), 1, 7));
    screen.harness.detectChanges();

    await screen.press('Next');
    screen.http.expectOne(`${API}?page=2&plate=a`).flush(pageOf(FLEET.slice(5), 2, 7));
    screen.harness.detectChanges();

    expect(screen.said('.pager p')).toEqual(['Page 2 of 2, 7 motorcycles']);
    expect(screen.button('Clear the search')).toBeDefined();
  });

  it('only the last thing asked for is shown', async () => {
    const screen = await openedAt('/motorcycles');
    const first = screen.http.expectOne(`${API}?page=1`);

    screen.input('Part of the plate').value = 'abc';
    await screen.press('Search');
    screen.http.expectOne(`${API}?page=1&plate=abc`).flush(pageOf(FLEET.slice(0, 1)));
    screen.harness.detectChanges();

    expect(first.cancelled).toBe(true);
    expect(screen.said('tbody .plate')).toEqual(['ABC1D23']);
  });

  it.each(['Next', 'Previous'])('a page that no longer exists, asked by "%s", gives the last one that does', async (which) => {
    const screen = await fleetRead();
    const turn = async (name: string, page: number) => {
      await screen.press(name);
      screen.http.expectOne(`${API}?page=${page}`).flush(pageOf(FLEET.slice(5), page, 11));
      screen.harness.detectChanges();
    };
    if (which === 'Previous') {
      await turn('Next', 2);
      await turn('Next', 3);
    }

    // other people removed motorcycles until 5 are left: page 1 is all there is
    await screen.press(which);
    screen.http.expectOne(`${API}?page=2`).flush(pageOf([], 2, 5));
    screen.harness.detectChanges();
    screen.http.expectOne(`${API}?page=1`).flush(pageOf(FLEET.slice(0, 5), 1, 5));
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
});
