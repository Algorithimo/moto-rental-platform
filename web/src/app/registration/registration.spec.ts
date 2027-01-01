import { Location } from '@angular/common';
import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { Session } from '../auth/session';
import { DRIVER, FakeProvider, provideApp } from '../auth/testing';

import { ok } from '../motorcycles/testing';
import { D1, ME, openedAsDriver } from './testing';

const provideDriver = () => {
  sessionStorage.clear();
  const provider = new FakeProvider();
  provider.completion = DRIVER;
  TestBed.configureTestingModule({ providers: provideApp(provider) });
};

/** Presses an item of the menu and answers that the person is not registered. */
async function byTheMenu(harness: RouterTestingHarness) {
  const menu = [...harness.routeNativeElement!.ownerDocument.querySelectorAll<HTMLElement>('nav a')];
  menu.find((link) => link.textContent?.trim() === 'My registration')!.click();
  await harness.fixture.whenStable();
  harness.detectChanges();
  TestBed.inject(HttpTestingController).expectOne(ME).flush({ detail: 'Driver not found' }, { status: 404, statusText: 'Not Found' });
  await harness.fixture.whenStable();
  harness.detectChanges();
}

/** A driver who is not registered comes back from the provider: the shell is not there yet. */
async function signedInAndNotRegistered() {
  provideDriver();
  const harness = await RouterTestingHarness.create();
  await harness.navigateByUrl('/status');
  await harness.navigateByUrl('/signin/callback?code=the-code&state=the-state');
  await harness.fixture.whenStable();
  harness.detectChanges();
  const http = TestBed.inject(HttpTestingController);
  http.expectOne(ME).flush({ detail: 'Driver not found' }, { status: 404, statusText: 'Not Found' });
  await harness.fixture.whenStable();
  harness.detectChanges();
  // the read of the sign-up, which opened
  http.expectOne(ME).flush({ detail: 'Driver not found' }, { status: 404, statusText: 'Not Found' });
  harness.detectChanges();
  return { harness, http, url: () => TestBed.inject(Router).url };
}

/** The name and the value of each line of what is stored. */
const facts = (screen: Awaited<ReturnType<typeof openedAsDriver>>) =>
  screen.all('dl > div').map((line) => [line.querySelector('dt')?.textContent?.trim(), line.querySelector('dd')?.textContent?.trim()]);

describe('My registration', () => {
  it('UT-046 says "Loading your registration" while the API is asked', async () => {
    const screen = await openedAsDriver('/registration');

    expect(screen.said('[role="status"] p')).toEqual(['Loading your registration']);
    expect(screen.http.expectOne(ME).request.method).toBe('GET');
  });

  it('UT-047 shows what is stored about the driver, with the photo received', async () => {
    const screen = await openedAsDriver('/registration');

    screen.http.expectOne(ME).flush(ok(D1));
    screen.harness.detectChanges();

    expect(facts(screen)).toEqual([
      ['Name', 'Driver One'],
      ['Company number (CNPJ)', '12.345.678/0001-95'],
      ['Birth date', '15 May 1990'],
      ['Licence number (CNH)', '12345678901'],
      ['Licence category', 'A'],
    ]);
    expect(screen.said('[role="status"] p')).toEqual(['Licence photo: received']);
    expect(screen.link('Choose a motorcycle').getAttribute('href')).toBe('/rent');
    expect(screen.link('Send another photo').getAttribute('href')).toBe('/registration/photo');
    expect(screen.page().textContent).not.toContain(D1.id);
  });

  it('UT-048 says that the photo was not sent, and leads to send it', async () => {
    const screen = await openedAsDriver('/registration');

    screen.http.expectOne(ME).flush(ok({ ...D1, cnhImageUrl: null, cnhImageReceived: false }));
    screen.harness.detectChanges();

    expect(screen.said('[role="status"] p')).toEqual(['Licence photo: not sent']);
    expect(screen.said('a')).toContain('Send the photo');
    expect(screen.link('Send the photo').getAttribute('href')).toBe('/registration/photo');
    expect(screen.said('a')).not.toContain('Choose a motorcycle');
    expect(screen.said('a')).not.toContain('Send another photo');
    expect(facts(screen).length).toBe(5);
  });

  it('UT-050 says the sentence of the API after a 500, and "Try again" reads again', async () => {
    const screen = await openedAsDriver('/registration');

    screen.http.expectOne(ME).flush({ detail: 'An error occurred while processing your request' }, { status: 500, statusText: 'Internal Server Error' });
    screen.harness.detectChanges();
    expect(screen.said('[role="alert"] p')).toEqual(['An error occurred while processing your request']);
    expect(screen.said('[role="status"]')).toEqual([]);

    await screen.press('Try again');
    expect(screen.said('[role="status"] p')).toEqual(['Loading your registration']);
    expect(screen.said('[role="alert"]')).toEqual([]);
    screen.http.expectOne(ME).flush(ok(D1));
    screen.harness.detectChanges();
    expect(facts(screen).length).toBe(5);
  });

  it('UT-049 says that who asks is not registered, and leads to the sign-up without moving by itself', async () => {
    const screen = await openedAsDriver('/registration');

    screen.http.expectOne(ME).flush({ detail: 'Driver not found' }, { status: 404, statusText: 'Not Found' });
    await screen.harness.fixture.whenStable();
    screen.harness.detectChanges();

    expect(screen.said('.nothing p')).toEqual(['You are not registered as a driver yet']);
    expect(screen.link('Sign up').getAttribute('href')).toBe('/registration/sign-up');
    expect(screen.said('[role="alert"]')).toEqual([]);
    expect(TestBed.inject(Router).url).toBe('/registration');
  });

  it('says the same birth date with the browser in any time zone', async () => {
    // the zone of the process, which Node reads again at each date; the project has no types of Node
    const { env } = (globalThis as unknown as { process: { env: Record<string, string | undefined> } }).process;
    const zone = env['TZ'];
    const said: (string | undefined)[] = [];
    try {
      for (const other of ['Asia/Tokyo', 'Pacific/Pago_Pago']) {
        env['TZ'] = other;
        TestBed.resetTestingModule();
        const screen = await openedAsDriver('/registration');
        screen.http.expectOne(ME).flush(ok(D1));
        screen.harness.detectChanges();
        said.push(facts(screen)[2][1]);
      }
    } finally {
      env['TZ'] = zone;
    }

    expect(said).toEqual(['15 May 1990', '15 May 1990']);
  });

  it('says to category B that only A or AB can rent, and offers no motorcycle', async () => {
    const screen = await openedAsDriver('/registration');

    screen.http.expectOne(ME).flush(ok({ ...D1, cnhType: 'B' }));
    screen.harness.detectChanges();

    expect(screen.said('a')).not.toContain('Choose a motorcycle');
    expect(screen.said('a')).toContain('Send another photo');
    expect(screen.page().textContent).toContain('Only A or AB can rent');
  });

  it('UT-029, UT-002 leads a new driver who has just signed in to the sign-up, and Back does not return to an empty registration', async () => {
    const screen = await signedInAndNotRegistered();

    expect(screen.url()).toBe('/registration/sign-up');
    expect(screen.harness.fixture.nativeElement.querySelector('h1')?.textContent).toBe('Sign up as a driver');

    TestBed.inject(Location).back();
    await screen.harness.fixture.whenStable();
    expect(TestBed.inject(Location).path()).toBe('/status');
  });

  it('UT-049 says to who comes by the menu after that landing that they are not registered, and does not move', async () => {
    const screen = await signedInAndNotRegistered();

    await byTheMenu(screen.harness);

    expect(screen.url()).toBe('/registration');
    expect(screen.harness.fixture.nativeElement.querySelector('.nothing p')?.textContent).toBe('You are not registered as a driver yet');
  });

  it('does not take the sign-in that led to another screen as the way to My registration', async () => {
    provideDriver();
    const harness = await RouterTestingHarness.create();
    TestBed.inject(Session).keepAddress('/rentals');
    await harness.navigateByUrl('/signin/callback?code=the-code&state=the-state');
    await harness.fixture.whenStable();
    harness.detectChanges();

    await byTheMenu(harness);

    expect(TestBed.inject(Router).url).toBe('/registration');
  });

  it('does not take Back to the entry of the sign-in as a new sign-in', async () => {
    provideDriver();
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/signin/callback?code=the-code&state=the-state');
    await harness.fixture.whenStable();
    const http = TestBed.inject(HttpTestingController);
    await harness.navigateByUrl('/status');
    // a test has no bootstrap, which is what makes the router hear Back
    TestBed.inject(Router).setUpLocationChangeListener();

    TestBed.inject(Location).back();
    await new Promise((done) => setTimeout(done));
    await harness.fixture.whenStable();
    harness.detectChanges();
    const [left, back] = http.match(ME);
    expect(left.cancelled).toBe(true);
    back.flush({ detail: 'Driver not found' }, { status: 404, statusText: 'Not Found' });
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/registration');
  });
});
