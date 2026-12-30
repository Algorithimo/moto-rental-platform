import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { Subscription } from 'rxjs';

import { APP_CONFIG } from '../config/app-config';
import { authInterceptor } from './auth.interceptor';
import { Failure, IDENTITY_PROVIDER, Tokens } from './identity-provider';
import { Session } from './session';
import { ADMIN, FakeProvider, tokensOf } from './testing';

@Component({ template: '' })
class Screen {}

describe('authInterceptor', () => {
  const list = 'http://api.test/api/admin/motorcycles';
  const next = tokensOf('Admin One', ['admin'], 2);
  let provider: FakeProvider;
  let session: Session;
  let http: HttpTestingController;
  let answers: unknown[];

  beforeEach(async () => {
    sessionStorage.clear();
    provider = new FakeProvider();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '**', component: Screen }]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: APP_CONFIG, useValue: { apiUrl: 'http://api.test' } },
        { provide: IDENTITY_PROVIDER, useValue: provider },
      ],
    });
    session = TestBed.inject(Session);
    http = TestBed.inject(HttpTestingController);
    answers = [];
    await session.complete('/signin/callback');
    await TestBed.inject(Router).navigateByUrl('/motorcycles');
    provider.asked = [];
  });

  afterEach(() => http.verify({ ignoreCancelled: true }));

  const get = (url = list): Subscription =>
    TestBed.inject(HttpClient)
      .get(url)
      .subscribe({ next: (body) => answers.push(body), error: ({ status }) => answers.push(status) });
  const answer = (status: number, url = list) =>
    http.expectOne(url).flush({ status }, { status, statusText: 'Other' });
  const settled = () => new Promise((resolve) => setTimeout(resolve));
  const sentToken = (url = list) => http.expectOne(url).request.headers.get('Authorization');
  const address = () => TestBed.inject(Router).url;

  it('sends the token to the API', () => {
    get();

    expect(sentToken()).toBe(`Bearer ${ADMIN.accessToken}`);
  });

  it.each(['/config.json', 'http://api.test/health', 'http://api.test.evil/api/admin/motorcycles', 'http://evil.test/api/x'])(
    'sends no token anywhere else: %s',
    (url) => {
      get(url);

      expect(sentToken(url)).toBeNull();
    },
  );

  it('sends no token to the API when nobody is signed in', async () => {
    await session.signOut();

    get();

    expect(sentToken()).toBeNull();
  });

  it('on a 401 renews the token and repeats the same request once', async () => {
    provider.renewal = next;
    TestBed.inject(HttpClient)
      .post(list, { plate: 'ABC1D23' }, { headers: { 'Idempotency-Key': 'key-1' } })
      .subscribe((body) => answers.push(body));
    answer(401);
    await settled();

    const { request } = http.expectOne(list);
    expect(request.method).toBe('POST');
    expect(request.body).toEqual({ plate: 'ABC1D23' });
    expect(request.headers.get('Idempotency-Key')).toBe('key-1');
    expect(request.headers.get('Authorization')).toBe(`Bearer ${next.accessToken}`);
    expect(provider.asked).toEqual(['renew']);
  });

  it('gives the answer of the repeated request to who asked, on the same screen', async () => {
    provider.renewal = next;
    get();
    answer(401);
    await settled();
    answer(200);

    expect(answers).toEqual([{ status: 200 }]);
    expect(address()).toBe('/motorcycles');
  });

  it('several 401 together make one renewal, and each request is repeated', async () => {
    provider.renewal = next;
    [1, 2, 3].forEach((page) => get(`${list}?page=${page}`));
    [1, 2, 3].forEach((page) => answer(401, `${list}?page=${page}`));
    await settled();
    [1, 2, 3].forEach((page) => answer(200, `${list}?page=${page}`));

    expect(answers).toHaveLength(3);
    expect(provider.asked).toEqual(['renew']);
  });

  it('a 401 that arrives after another request renewed repeats with the new token, and does not renew again', async () => {
    provider.renewal = next;
    get(`${list}?page=1`);
    get(`${list}?page=2`);
    answer(401, `${list}?page=1`);
    await settled();
    answer(200, `${list}?page=1`);
    answer(401, `${list}?page=2`);
    await settled();

    expect(sentToken(`${list}?page=2`)).toBe(`Bearer ${next.accessToken}`);
    expect(provider.asked).toEqual(['renew']);
  });

  it('a second 401 ends the session and is not repeated', async () => {
    provider.renewal = next;
    get();
    answer(401);
    await settled();
    answer(401);
    await settled();

    expect(answers).toEqual([401]);
    expect(session.person()).toBeNull();
    expect(address()).toBe('/signin/ended');
    expect(provider.asked).toEqual(['renew', 'forget']);
  });

  it('a refused renewal shows that the session ended, and gives the 401 to who asked', async () => {
    provider.renewal = 'refused';
    get();
    answer(401);
    await settled();

    expect(answers).toEqual([401]);
    expect(address()).toBe('/signin/ended');
  });

  it('a renewal with no answer puts the person out, once for the requests that wait, and gives each its 401', async () => {
    provider.renewal = 'no-answer';
    const navigations = vi.spyOn(TestBed.inject(Router), 'navigateByUrl');
    get(`${list}?page=1`);
    get(`${list}?page=2`);
    answer(401, `${list}?page=1`);
    answer(401, `${list}?page=2`);
    await settled();

    expect(answers).toEqual([401, 401]);
    expect(address()).toBe('/signin/unavailable');
    expect(navigations).toHaveBeenCalledOnce();
    expect(session.person()).toBeNull();
    expect(session.accessToken).toBeUndefined();
    expect(session.wasSignedIn()).toBe(false);
    expect(session.atProvider()).toBe('maybe-open');
    expect(provider.asked).toEqual(['renew', 'forget']);
  });

  it.each([200, 409, 500])('with the provider down, a token that still works puts nobody out: %i', async (status) => {
    provider.answers = false;
    provider.renewal = 'no-answer';
    get();
    answer(status);
    await settled();

    expect(session.person()?.name).toBe('Admin One');
    expect(address()).toBe('/motorcycles');
    expect(provider.asked).toEqual([]);
  });

  it('a screen that is left while it waits cancels its own request and not the renewal of the others', async () => {
    let arrive: (answer: Tokens | Failure) => void = () => undefined;
    provider.renewal = new Promise((resolve) => (arrive = resolve));
    const left = get(`${list}?page=1`);
    get(`${list}?page=2`);
    answer(401, `${list}?page=1`);
    answer(401, `${list}?page=2`);

    left.unsubscribe();
    arrive(next);
    await settled();

    http.expectNone(`${list}?page=1`);
    answer(200, `${list}?page=2`);
    expect(answers).toEqual([{ status: 200 }]);
  });

  it('on a 403 shows that the account may not, and repeats nothing', async () => {
    get();
    answer(403);
    await settled();

    expect(answers).toEqual([403]);
    expect(address()).toBe('/signin/forbidden');
    expect(session.person()?.name).toBe('Admin One');
    expect(provider.asked).toEqual([]);
  });

  it('a 403 after a renewal shows that the account may not, because the role was taken away', async () => {
    provider.renewal = tokensOf('Admin One', [], 2);
    get();
    answer(401);
    await settled();
    answer(403);
    await settled();

    expect(answers).toEqual([403]);
    expect(address()).toBe('/signin/forbidden');
  });

  it.each([401, 403])('a %i that arrives after the sign-out changes no screen', async (status) => {
    get();
    await session.signOut();
    await TestBed.inject(Router).navigateByUrl('/signed-out');
    answer(status);
    await settled();

    expect(answers).toEqual([status]);
    expect(address()).toBe('/signed-out');
    expect(provider.asked).toEqual(['sign-out']);
  });

  it.each<Failure>(['refused', 'no-answer'])('a renewal that fails after the sign-out changes no screen: %s', async (failure) => {
    let arrive: (answer: Failure) => void = () => undefined;
    provider.renewal = new Promise((resolve) => (arrive = resolve));
    get();
    answer(401);
    await session.signOut();
    await TestBed.inject(Router).navigateByUrl('/signed-out');
    arrive(failure);
    await settled();

    expect(address()).toBe('/signed-out');
  });

  it.each([404, 409, 500])('any other answer reaches who asked as it came: %i', async (status) => {
    get();
    answer(status);
    await settled();

    expect(answers).toEqual([status]);
    expect(address()).toBe('/motorcycles');
    expect(provider.asked).toEqual([]);
  });

  it('any other answer reaches who asked as it came: no answer', async () => {
    get();
    http.expectOne(list).error(new ProgressEvent('error'));
    await settled();

    expect(answers).toEqual([0]);
    expect(address()).toBe('/motorcycles');
  });
});
