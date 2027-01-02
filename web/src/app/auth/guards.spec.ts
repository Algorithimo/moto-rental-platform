import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { routes } from '../app.routes';
import { Session } from './session';
import { ADMIN, DRIVER, FakeProvider, provideApp, tokensOf } from './testing';

const OF_ADMIN = ['/motorcycles', '/motorcycles/new', '/notifications'];
const OF_DRIVER = ['/registration', '/registration/sign-up', '/registration/photo', '/rent', '/rent/confirm', '/rentals', '/rentals/:id', '/rentals/:id/return', '/rentals/:id/payment'];
/** With nothing chosen, the confirmation gives its place to the list. */
const DRIVER_SEES = OF_DRIVER.map((url) => (url === '/rent/confirm' ? '/rent' : url));
/** Every address inside the menu, read from the routes: a new one with no role is seen here. */
const AREAS = routes.flatMap(({ children }) => children ?? []).map(({ path }) => `/${path}`);

describe('guards', () => {
  let provider: FakeProvider;
  let session: Session;

  beforeEach(() => {
    sessionStorage.clear();
    provider = new FakeProvider();
    TestBed.configureTestingModule({ providers: provideApp(provider) });
    session = TestBed.inject(Session);
  });

  const signedInAs = async (tokens: typeof ADMIN) => {
    provider.completion = tokens;
    await session.complete('/signin/callback');
    provider.asked = [];
  };
  const visit = async (url: string) => {
    await TestBed.inject(Router).navigateByUrl(url);
    return TestBed.inject(Router).url;
  };
  const opened = async () => {
    await RouterTestingHarness.create();
    const urls = [];
    for (const url of AREAS) {
      urls.push(await visit(url));
    }
    return urls;
  };

  it('with nobody signed in, an area leads to the sign-in and its address is kept', async () => {
    for (const url of AREAS) {
      expect(await visit(`${url}?page=2`)).toBe('/');
      expect(session.takeAddress()).toBe(`${url}?page=2`);
    }
    expect(provider.asked).toEqual([]);
  });

  it('after a reload, an area resumes the session, and the person comes back to it', async () => {
    sessionStorage.setItem('signed-in', 'yes');

    await visit('/notifications');

    expect(provider.asked).toEqual(['resume']);
    expect(session.takeAddress()).toBe('/notifications');
  });

  it('after a reload with the provider silent, an area leads to "unavailable" and its address is kept', async () => {
    sessionStorage.setItem('signed-in', 'yes');
    provider.answers = false;

    expect(await visit('/notifications')).toBe('/signin/unavailable');
    expect(session.wasSignedIn()).toBe(true);
    expect(session.takeAddress()).toBe('/notifications');
  });

  it('an administrator opens each address of the administrator, and none of the driver', async () => {
    await signedInAs(ADMIN);

    expect(await opened()).toEqual([...OF_ADMIN, ...OF_DRIVER.map(() => '/signin/forbidden')]);
  });

  it('a driver opens each address of the driver, and none of the administrator', async () => {
    await signedInAs(DRIVER);

    expect(await opened()).toEqual([...OF_ADMIN.map(() => '/signin/forbidden'), ...DRIVER_SEES]);
  });

  it('who has both roles opens every area', async () => {
    await signedInAs(tokensOf('Both', ['admin', 'driver']));
    expect(await opened()).toEqual([...OF_ADMIN, ...DRIVER_SEES]);
  });

  it('who has no role opens no area', async () => {
    await signedInAs(tokensOf('Nobody', []));
    expect(await opened()).toEqual(AREAS.map(() => '/signin/forbidden'));
  });

  it('with nobody signed in, the refusal leads to the sign-in, and the person then sees the first screen of their role', async () => {
    expect(await visit('/signin/forbidden')).toBe('/');
    await signedInAs(ADMIN);
    expect(session.takeAddress()).toBe('/motorcycles');
  });

  it('after a reload, the refusal resumes the session, and the person comes back to the first screen of their role', async () => {
    sessionStorage.setItem('signed-in', 'yes');

    await visit('/signin/forbidden');

    expect(provider.asked).toEqual(['resume']);
    await signedInAs(ADMIN);
    expect(session.takeAddress()).toBe('/motorcycles');
  });

  it('the start leads who is signed in to the first screen of their role', async () => {
    await signedInAs(ADMIN);
    expect(await visit('/')).toBe('/motorcycles');

    await signedInAs(DRIVER);
    expect(await visit('/status')).toBe('/status');
    expect(await visit('/')).toBe('/registration');
  });

  it.each(['/signed-out', '/signin/ended'])('%s is not said to who is signed in: it leads to their first screen', async (url) => {
    await signedInAs(DRIVER);
    expect(await visit(url)).toBe('/registration');
  });

  it.each(['/signed-out', '/signin/ended'])('%s is not said in a tab that was signed in: it resumes the session', async (url) => {
    sessionStorage.setItem('signed-in', 'yes');
    expect(await visit(url)).not.toBe(url);
    expect(provider.asked).toEqual(['resume']);
  });

  it('the start resumes a tab that was signed in, and stays for who was not', async () => {
    expect(await visit('/status')).toBe('/status');
    expect(await visit('/')).toBe('/');
    expect(provider.asked).toEqual([]);

    await visit('/status');
    sessionStorage.setItem('signed-in', 'yes');
    await visit('/');
    expect(provider.asked).toEqual(['resume']);
  });
});
