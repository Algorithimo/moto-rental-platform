import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { App } from './app';
import { Session } from './auth/session';
import { FakeProvider, provideApp, tokensOf } from './auth/testing';

const OUTSIDE = ['/', '/signin/callback', '/signin/unavailable', '/signin/ended', '/signed-out', '/status', '/any/screen'];
const INSIDE = ['/motorcycles', '/motorcycles/new', '/notifications', '/rent', '/rent/confirm', '/rentals', '/rentals/1', '/rentals/1/return', '/registration', '/registration/sign-up', '/registration/photo'];

describe('App', () => {
  beforeEach(() => sessionStorage.clear());

  /** Opens each address and tells how many main regions it has, and what of the menu is inside one. */
  async function regions(addresses: string[]) {
    const fixture = TestBed.createComponent(App);
    const seen = [];
    for (const address of addresses) {
      await TestBed.inject(Router).navigateByUrl(address);
      fixture.detectChanges();
      const page = fixture.nativeElement as HTMLElement;
      seen.push([address, page.querySelectorAll('main').length, page.querySelectorAll('main nav, main header').length]);
    }
    return seen;
  }
  const oneMain = (addresses: string[]) => addresses.map((address) => [address, 1, 0]);

  it('has one main region at each address with nobody signed in', async () => {
    const provider = new FakeProvider();
    provider.completion = 'not-asked';
    TestBed.configureTestingModule({ providers: provideApp(provider) });

    expect(await regions(OUTSIDE)).toEqual(oneMain(OUTSIDE));
  });

  it('has one main region at each address of who is signed in, with the menu outside it', async () => {
    const provider = new FakeProvider();
    provider.completion = tokensOf('Both', ['admin', 'driver']);
    TestBed.configureTestingModule({ providers: provideApp(provider) });
    await TestBed.inject(Session).complete('/signin/callback');
    const addresses = [...INSIDE, '/signin/forbidden', '/status', '/any/screen'];

    expect(await regions(addresses)).toEqual(oneMain(addresses));
  });
});
