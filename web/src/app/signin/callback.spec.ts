import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { Session } from '../auth/session';
import { FakeProvider, provideApp } from '../auth/testing';

describe('Callback', () => {
  const callback = '/signin/callback?code=the-code&state=the-state';
  let provider: FakeProvider;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    sessionStorage.clear();
    provider = new FakeProvider();
    TestBed.configureTestingModule({ providers: provideApp(provider) });
    harness = await RouterTestingHarness.create();
  });

  const url = () => TestBed.inject(Router).url;
  const comeBack = async (address = callback) => {
    await harness.navigateByUrl(address);
    await harness.fixture.whenStable();
  };

  it('UT-004 says "Signing you in" while the code is exchanged, and the button cannot be pressed', async () => {
    let asked = '';
    provider.complete = (address: string) => {
      asked = address;
      return new Promise(() => undefined);
    };
    await harness.navigateByUrl(callback);
    harness.detectChanges();

    const page = harness.routeNativeElement;
    expect(page?.querySelector('[role="status"]')?.textContent).toBe('Signing you in');
    expect(page?.querySelector('button')?.disabled).toBe(true);
    expect(asked).toBe(callback);
  });

  it('the callback leads to the address asked for, and its own does not stay in the history', async () => {
    await harness.navigateByUrl('/status');
    TestBed.inject(Session).keepAddress('/notifications');

    await comeBack();
    expect(url()).toBe('/notifications');

    TestBed.inject(Location).back();
    await harness.fixture.whenStable();
    expect(TestBed.inject(Location).path()).toBe('/status');
  });

  it('with no address asked for, leads to the first screen of the role', async () => {
    await comeBack();

    expect(url()).toBe('/motorcycles');
  });

  it('the callback opened with no code, or a second time, leads to the start', async () => {
    provider.completion = 'not-asked';

    await comeBack('/signin/callback');

    expect(url()).toBe('/');
  });

  it.each([
    ['refused', '/signin/ended'],
    ['no-answer', '/signin/unavailable'],
  ] as const)('when the exchange is %s, leads to %s', async (answer, address) => {
    provider.completion = answer;

    await comeBack();

    expect(url()).toBe(address);
  });
});
