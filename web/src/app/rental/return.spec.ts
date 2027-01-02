import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { ACTIVE } from '../api/testing';
import { ok, openedAt } from '../motorcycles/testing';
import { openedAsDriver } from '../registration/testing';

const RENTAL_URL = `http://api.test/api/rentals/${ACTIVE.id}`;
const ADDRESS = `/rentals/${ACTIVE.id}/return`;

type Screen = Awaited<ReturnType<typeof openedAsDriver>>;

const problem = (status: number, detail: string) => ({ title: 'Refused', status, detail });
const FAILED = 'An error occurred while processing your request';

const url = () => TestBed.inject(Router).url;
const alert = (screen: Screen) => screen.said('[role="alert"] p');
const status = (screen: Screen) => screen.said('[role="status"]');
const actions = (screen: Screen) => screen.said('.actions > *');
const facts = (screen: Screen) => screen.said('.facts > div');

function answerRead(screen: Screen, rental: object = ACTIVE) {
  screen.http.expectOne(RENTAL_URL).flush(ok(rental));
  screen.harness.detectChanges();
}

async function opened(rental: object = ACTIVE) {
  const screen = await openedAsDriver(ADDRESS);
  answerRead(screen, rental);
  return screen;
}

describe('return, the screen and its read', () => {
  it('asks for the role of the driver', async () => {
    const screen = await openedAt(ADDRESS);

    expect(url()).toBe('/signin/forbidden');
    screen.http.expectNone(RENTAL_URL);
  });

  it('says that the rental is being loaded', async () => {
    const screen = await openedAsDriver(ADDRESS);

    expect(screen.said('h1')).toEqual(['Return the motorcycle']);
    expect(status(screen)).toEqual(['Loading the rental']);
    screen.http.expectOne(RENTAL_URL);
  });

  it.each([404, 400])('says that the rental was not found after a %i, and leads to the rentals', async (code) => {
    const screen = await openedAsDriver(ADDRESS);

    screen.http.expectOne(RENTAL_URL).flush(problem(code, 'Rental not found'), { status: code, statusText: 'Refused' });
    screen.harness.detectChanges();

    expect(alert(screen)).toEqual(['Rental not found']);
    expect(actions(screen)).toEqual(['See my rentals']);
    expect(screen.link('See my rentals').getAttribute('href')).toBe('/rentals');
  });

  it('shows the sentence of the API after another failure, and reads again', async () => {
    const screen = await openedAsDriver(ADDRESS);

    screen.http.expectOne(RENTAL_URL).flush(problem(500, FAILED), { status: 500, statusText: 'Error' });
    screen.harness.detectChanges();

    expect(alert(screen)).toEqual([FAILED]);
    await screen.press('Try again');
    screen.http.expectOne(RENTAL_URL);
    expect(status(screen)).toEqual(['Loading the rental']);
  });
});
