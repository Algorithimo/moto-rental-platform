import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { Session } from '../auth/session';
import { ADMIN, DRIVER, FakeProvider, provideApp } from '../auth/testing';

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
