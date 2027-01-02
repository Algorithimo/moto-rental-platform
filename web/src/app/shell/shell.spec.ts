import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { Session } from '../auth/session';
import { ADMIN, DRIVER, FakeProvider, provideApp } from '../auth/testing';
import { Renting } from '../rental/renting';

describe('Shell', () => {
  let provider: FakeProvider;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    sessionStorage.clear();
    provider = new FakeProvider();
    TestBed.configureTestingModule({ providers: provideApp(provider) });
    harness = await RouterTestingHarness.create();
  });

  const signInAs = async (tokens: typeof ADMIN) => {
    provider.completion = tokens;
    await TestBed.inject(Session).complete('/signin/callback');
    await harness.navigateByUrl('/');
    harness.detectChanges();
  };
  const page = () => harness.fixture.nativeElement as HTMLElement;
  const links = () => [...page().querySelectorAll<HTMLAnchorElement>('nav[aria-label="Main"] a')];
  const menu = () => links().map((link) => [link.textContent?.trim(), link.getAttribute('href')]);
  /** Presses each link, and reads the address it leads to and the links that are marked as open. */
  const pressed = async () => {
    const seen = [];
    for (const link of links()) {
      link.click();
      await harness.fixture.whenStable();
      harness.detectChanges();
      const open = links().filter((other) => other.getAttribute('aria-current') === 'page');
      seen.push([TestBed.inject(Router).url, open.map((other) => other.textContent?.trim())]);
    }
    return seen;
  };
  const signOut = () => [...page().querySelectorAll('button')].find((button) => button.textContent?.trim() === 'Sign out');

  it('UT-105 the menu of the administrator', async () => {
    await signInAs(ADMIN);

    expect(page().textContent).toContain('Admin One');
    expect(menu()).toEqual([
      ['Motorcycles', '/motorcycles'],
      ['Notifications', '/notifications'],
    ]);
    expect(signOut()).toBeDefined();
    expect(await pressed()).toEqual([
      ['/motorcycles', ['Motorcycles']],
      ['/notifications', ['Notifications']],
    ]);
  });

  it('UT-106 the menu of the driver', async () => {
    await signInAs(DRIVER);

    expect(page().textContent).toContain('Driver One');
    expect(menu()).toEqual([
      ['Rent', '/rent'],
      ['My rentals', '/rentals'],
      ['My registration', '/registration'],
    ]);
    expect(signOut()).toBeDefined();
    expect(await pressed()).toEqual([
      ['/rent', ['Rent']],
      ['/rentals', ['My rentals']],
      ['/registration', ['My registration']],
    ]);
  });

  it.each([
    ['/rent', 'Rent'],
    ['/rentals/8a820e54-608f-4a22-bf88-d4fa97cdcdfd', 'My rentals'],
    ['/rentals/8a820e54-608f-4a22-bf88-d4fa97cdcdfd/return', 'My rentals'],
  ])('keeps the menu marked at %s', async (url, title) => {
    await signInAs(DRIVER);
    await harness.navigateByUrl(url);
    harness.detectChanges();

    expect(links().filter((link) => link.getAttribute('aria-current') === 'page').map((link) => link.textContent?.trim())).toEqual([title]);
  });

  it('keeps "Rent" marked at the confirmation', async () => {
    await signInAs(DRIVER);
    const plan = { plan: 'Days7', days: 7, dailyRate: 30, totalAmount: 210, earlyReturnPenaltyPercent: 20, extraDayCharge: 50, startDate: '2030-06-11T00:00:00', expectedEndDate: '2030-06-18T00:00:00' };
    TestBed.inject(Renting).choice.set({ motorcycle: { id: 'm', identifier: 'MOTO-001', year: 2027, model: 'Model A', plate: 'ABC1D23' }, plan });

    await harness.navigateByUrl('/rent/confirm');
    harness.detectChanges();

    expect(TestBed.inject(Router).url).toBe('/rent/confirm');
    expect(links().filter((link) => link.getAttribute('aria-current') === 'page').map((link) => link.textContent?.trim())).toEqual(['Rent']);
  });

  it('"Sign out" shows at once that the person signed out, with nothing of the role', async () => {
    await signInAs(ADMIN);

    signOut()?.click();
    await harness.fixture.whenStable();
    harness.detectChanges();

    expect(TestBed.inject(Router).url).toBe('/signed-out');
    expect(page().textContent).not.toContain('Admin One');
    expect(page().querySelector('nav')).toBeNull();
    expect(provider.asked).toEqual(['complete', 'sign-out']);
  });
});
