import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { Session } from '../auth/session';
import { ADMIN, FakeProvider, provideApp } from '../auth/testing';

describe('SignIn', () => {
  let provider: FakeProvider;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    sessionStorage.clear();
    provider = new FakeProvider();
    TestBed.configureTestingModule({ providers: provideApp(provider) });
    harness = await RouterTestingHarness.create();
  });

  const open = async (url: string) => {
    await harness.navigateByUrl(url);
    await settled();
  };
  const settled = async () => {
    await harness.fixture.whenStable();
    harness.detectChanges();
  };
  const page = () => harness.routeNativeElement as HTMLElement;
  const said = (role: 'status' | 'alert') => page().querySelector(`[role="${role}"]`)?.textContent?.trim();
  const buttons = () => [...page().querySelectorAll('button')];
  const labels = () => buttons().map((button) => button.textContent?.trim());
  const signedIn = () => TestBed.inject(Session).complete('/signin/callback');

  it('UT-001 says what the application is for and has one button', async () => {
    await open('/');

    expect(page().querySelector('h1')?.textContent).toBe('Rent a motorcycle by the day');
    expect(page().textContent).toContain('Sign in to choose a motorcycle, follow your rentals or manage the fleet.');
    expect(labels()).toEqual(['Sign in']);

    buttons()[0].click();
    expect(provider.asked).toEqual(['sign-in']);
  });

  it('UT-004 says "Signing you in" and the button cannot be pressed', async () => {
    await open('/');

    buttons()[0].click();
    harness.detectChanges();
    buttons()[0].click();

    expect(said('status')).toBe('Signing you in');
    expect(buttons()[0].disabled).toBe(true);
    expect(provider.asked).toEqual(['sign-in']);
    await settled();
    expect(buttons()[0].disabled).toBe(true);
  });

  it('UT-005 says that the sign-in is unavailable, and "Try again" asks again', async () => {
    provider.answers = false;
    await open('/');
    buttons()[0].click();
    await settled();

    expect(TestBed.inject(Router).url).toBe('/signin/unavailable');
    expect(said('alert')).toBe('Sign-in is unavailable now. Try again later');
    expect(labels()).toEqual(['Try again']);
    expect(page().textContent).not.toContain('signed out');
    expect(page().textContent).not.toContain('may still be open');

    buttons()[0].click();
    await settled();
    expect(provider.asked).toEqual(['sign-in', 'sign-in']);
    expect(said('alert')).toBe('Sign-in is unavailable now. Try again later');
    expect(buttons()[0].disabled).toBe(false);
  });

  it('who was put out because the provider did not answer is told so, and signs in anew with "Try again"', async () => {
    await signedIn();
    provider.renewal = 'no-answer';
    provider.answers = false;
    await TestBed.inject(Session).renew(ADMIN.accessToken);
    provider.asked = [];
    await open('/signin/unavailable');

    expect([...page().querySelectorAll('[role="alert"], [role="status"]')].map((told) => told.textContent?.trim())).toEqual([
      'Sign-in is unavailable now. Try again later',
      'You were signed out',
      'The sign-in service did not answer, so your session there may still be open. On a shared computer, close the browser',
    ]);
    expect(buttons()[0].disabled).toBe(false);

    provider.answers = true;
    buttons()[0].click();
    await settled();
    expect(provider.asked).toEqual(['sign-in']);
  });

  it('UT-006 says that the session ended and offers to sign in', async () => {
    await open('/signin/ended');

    expect(said('alert')).toBe('Your session ended. Sign in again');
    expect(labels()).toEqual(['Sign in']);
    buttons()[0].click();
    expect(provider.asked).toEqual(['sign-in']);
  });

  it('UT-007 says that the account may not open the page, and shows nothing of it', async () => {
    await signedIn();
    await open('/rent');

    expect(said('alert')).toBe('Your account may not open this page');
    expect(page().textContent).toContain('Sign in with an account that may open it.');
    expect(labels()).toEqual(['Sign in with another account']);
    expect(harness.fixture.nativeElement.querySelector('nav')).toBeNull();
    expect(page().querySelectorAll('h1')).toHaveLength(1);
  });

  it('UT-007 "Sign in with another account" signs out first', async () => {
    await signedIn();
    await open('/signin/forbidden');

    buttons()[0].click();
    await settled();

    expect(provider.asked).toEqual(['complete', 'sign-out']);
    expect(TestBed.inject(Router).url).toBe('/signed-out');
  });

  it('UT-008 says that the person signed out, and shows nothing of the role', async () => {
    await open('/signed-out');

    expect(said('status')).toBe('You signed out');
    expect(said('alert')).toBeUndefined();
    expect(labels()).toEqual(['Sign in again']);
    expect(harness.fixture.nativeElement.querySelector('nav')).toBeNull();
    buttons()[0].click();
    expect(provider.asked).toEqual(['sign-in']);
  });

  it('after a sign-out that the provider did not hear, says that the session there may still be open', async () => {
    await signedIn();
    let give: (answer: boolean) => void = () => undefined;
    provider.signOut = () => new Promise((resolve) => (give = resolve));
    void TestBed.inject(Session).signOut();
    await open('/signed-out');
    expect(buttons()[0].disabled).toBe(true);

    give(false);
    await settled();

    expect(said('status')).toBe('You signed out');
    expect(said('alert')).toBe(
      'The sign-in service did not answer, so your session there may still be open. On a shared computer, close the browser',
    );
    expect(buttons()[0].disabled).toBe(false);
  });

  it('the button is ready again when the browser brings the page back', async () => {
    await open('/');
    buttons()[0].click();
    await settled();
    expect(buttons()[0].disabled).toBe(true);

    window.dispatchEvent(new Event('pageshow'));
    await settled();

    expect(buttons()[0].disabled).toBe(false);
  });

  it.each(['/signed-out', '/signin/ended'])('%s brought back by the browser after a new sign-in resumes the session', async (url) => {
    await open(url);
    sessionStorage.setItem('signed-in', 'yes');

    window.dispatchEvent(new Event('pageshow'));
    await settled();

    expect(provider.asked).toEqual(['resume']);
    expect(said('status')).toBe('Signing you in');
    expect(said('alert')).toBeUndefined();
  });
});
