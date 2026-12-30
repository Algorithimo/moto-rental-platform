import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { Failure, IDENTITY_PROVIDER, Tokens } from './identity-provider';
import { Session } from './session';
import { ADMIN, DRIVER, FakeProvider, tokensOf } from './testing';

describe('Session', () => {
  let provider: FakeProvider;
  let session: Session;

  beforeEach(() => {
    sessionStorage.clear();
    provider = new FakeProvider();
    TestBed.configureTestingModule({ providers: [provideRouter([{ path: '**', children: [] }]), { provide: IDENTITY_PROVIDER, useValue: provider }] });
    session = TestBed.inject(Session);
  });

  const signedIn = async (tokens: Tokens = ADMIN) => {
    provider.completion = tokens;
    await session.complete('/signin/callback');
  };
  const stored = () => JSON.stringify([{ ...localStorage }, { ...sessionStorage }]);

  it('after the sign-in it knows the name and the roles, and no storage of the browser holds a token', async () => {
    provider.completion = ADMIN;

    expect(await session.complete('/signin/callback')).toBe('signed-in');

    expect(session.person()).toEqual({ name: 'Admin One', roles: ['admin'] });
    expect(session.accessToken).toBe(ADMIN.accessToken);
    expect(stored()).toBe('[{},{"signed-in":"yes"}]');
  });

  it('several renewals asked together are one', async () => {
    await signedIn();
    const next = tokensOf('Admin One', ['admin'], 2);
    provider.renewal = next;

    const answers = await Promise.all([1, 2, 3].map(() => session.renew(ADMIN.accessToken)));

    expect(answers).toEqual(['renewed', 'renewed', 'renewed']);
    expect(provider.asked).toEqual(['complete', 'renew']);
    expect(session.accessToken).toBe(next.accessToken);

    await session.renew(next.accessToken);
    expect(provider.asked).toEqual(['complete', 'renew', 'renew']);
  });

  it('a renewal brings the new roles', async () => {
    await signedIn();
    provider.renewal = tokensOf('Admin One', ['driver'], 2);

    await session.renew(ADMIN.accessToken);

    expect(session.person()?.roles).toEqual(['driver']);
  });

  it('a renewal that the provider refuses ends the session', async () => {
    await signedIn();
    provider.renewal = 'refused';

    expect(await session.renew(ADMIN.accessToken)).toBe('refused');

    expect(session.person()).toBeNull();
    expect(session.accessToken).toBeUndefined();
    expect(stored()).toBe('[{},{}]');
  });

  it('the end of the session drops the refresh token too, and a sign-out leaves that to the provider, which needs its hint', async () => {
    await signedIn();
    session.end();
    expect(provider.asked).toEqual(['complete', 'forget']);

    provider.asked = [];
    await signedIn();
    await session.signOut();
    expect(provider.asked).toEqual(['complete', 'sign-out']);
  });

  it('a renewal with no answer ends the session in the page, and the next sign-in starts clean', async () => {
    await signedIn();
    provider.asked = [];
    provider.renewal = 'no-answer';

    expect(await session.renew(ADMIN.accessToken)).toBe('no-answer');

    expect(session.person()).toBeNull();
    expect(session.accessToken).toBeUndefined();
    expect(stored()).toBe('[{},{}]');
    expect([session.putOut(), session.atProvider()]).toEqual([true, 'maybe-open']);
    expect(provider.asked).toEqual(['renew', 'forget']);

    await signedIn();
    expect([session.putOut(), session.atProvider()]).toEqual([false, 'closed']);
  });

  it('a renewal that arrives after the sign-out does not bring the person back', async () => {
    await signedIn();
    let arrive: (answer: Tokens | Failure) => void = () => undefined;
    provider.renewal = new Promise((resolve) => (arrive = resolve));
    const renewal = session.renew(ADMIN.accessToken);

    await session.signOut();
    arrive(tokensOf('Admin One', ['admin'], 2));

    expect(await renewal).toBe('signed-out');
    expect(session.person()).toBeNull();
    expect(session.accessToken).toBeUndefined();
    expect(stored()).toBe('[{},{}]');
  });

  it('signing out clears the person, the mark and the return address before the provider is asked, once', async () => {
    await signedIn();
    session.keepAddress('/motorcycles');
    let seen: unknown;
    const trip = provider.signOut;
    provider.signOut = () => {
      seen = [session.person(), session.accessToken, stored(), session.atProvider()];
      return trip();
    };

    await Promise.all([session.signOut(), session.signOut()]);

    expect(seen).toEqual([null, undefined, '[{},{}]', 'asking']);
    expect(session.atProvider()).toBe('closed');
    expect(provider.asked).toEqual(['complete', 'sign-out']);
  });

  it('signing out with the provider silent still signs out of the page, and says that the provider was not told', async () => {
    await signedIn();
    provider.answers = false;

    await session.signOut();

    expect(session.person()).toBeNull();
    expect(session.atProvider()).toBe('maybe-open');
  });

  it('resumes only in a tab that was signed in', async () => {
    await session.signIn();
    expect(session.wasSignedIn()).toBe(false);
    expect(provider.asked).toEqual(['sign-in']);

    sessionStorage.setItem('signed-in', 'yes');
    await session.signIn();
    expect(session.wasSignedIn()).toBe(true);
    expect(provider.asked).toEqual(['sign-in', 'resume']);
  });

  it('a resume that the provider refuses ends the session and is not tried again', async () => {
    sessionStorage.setItem('signed-in', 'yes');
    session.keepAddress('/motorcycles');
    provider.completion = 'refused';

    expect(await session.complete('/signin/callback')).toBe('refused');

    expect(session.wasSignedIn()).toBe(false);
    expect(stored()).toBe('[{},{}]');
  });

  it('after the sign-in the person goes back to the address they asked for, or to the first screen of their role', async () => {
    session.keepAddress('/notifications?page=2');
    await signedIn();
    expect(session.takeAddress()).toBe('/notifications?page=2');
    expect(session.takeAddress()).toBe('/motorcycles');

    await signedIn(DRIVER);
    expect(session.takeAddress()).toBe('/registration');
    await signedIn(tokensOf('Both', ['driver', 'admin']));
    expect(session.takeAddress()).toBe('/motorcycles');
    await signedIn(tokensOf('Nobody', []));
    expect(session.takeAddress()).toBe('/signin/forbidden');
  });
});
