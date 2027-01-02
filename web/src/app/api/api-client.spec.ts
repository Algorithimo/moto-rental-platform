import { TestBed } from '@angular/core/testing';
import { HttpEventType, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Observable } from 'rxjs';

import { Tokens } from '../auth/identity-provider';
import { Session } from '../auth/session';
import { DRIVER, FakeProvider, provideApp, tokensOf } from '../auth/testing';
import { APP_CONFIG } from '../config/app-config';
import { ApiClient, ApiStatus } from './api-client';
import { ok, pageOf } from '../motorcycles/testing';
import { D1 } from '../registration/testing';
import { AVAILABLE_URL, BIKES, PLANS, PLANS_URL } from '../rental/testing';

describe('ApiClient.health', () => {
  let http: HttpTestingController;
  let answers: ApiStatus[];

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: APP_CONFIG, useValue: { apiUrl: 'http://api.test' } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    answers = [];
  });

  afterEach(() => http.verify());

  const ask = () => TestBed.inject(ApiClient).health().subscribe((status) => answers.push(status));

  it('asks GET /health at the configured address and says available for Healthy', () => {
    ask();

    const request = http.expectOne('http://api.test/health');
    expect(request.request.method).toBe('GET');
    expect(request.request.headers.has('Authorization')).toBe(false);
    expect(request.request.withCredentials).toBe(false);
    request.flush('Healthy');

    expect(answers).toEqual(['available']);
  });

  it('says unavailable when there is no answer', () => {
    ask();

    http.expectOne('http://api.test/health').error(new ProgressEvent('error'));

    expect(answers).toEqual(['unavailable']);
  });

  it.each([429, 500, 503])('says unavailable for any other status: %i', (status) => {
    ask();

    http.expectOne('http://api.test/health').flush('Healthy', { status, statusText: 'Other' });

    expect(answers).toEqual(['unavailable']);
  });

  it.each([202, 206])('says unavailable for another 2xx with the body Healthy: %i', (status) => {
    ask();

    http.expectOne('http://api.test/health').flush('Healthy', { status, statusText: 'Other' });

    expect(answers).toEqual(['unavailable']);
  });

  it('says unavailable for a 200 that is not of the API', () => {
    ask();

    http.expectOne('http://api.test/health').flush('<!doctype html><title>Another program</title>');

    expect(answers).toEqual(['unavailable']);
  });

  it('gives up after five seconds and cancels the request', () => {
    vi.useFakeTimers();
    ask();
    const request = http.expectOne('http://api.test/health');

    vi.advanceTimersByTime(4999);
    expect(answers).toEqual([]);
    vi.advanceTimersByTime(1);

    expect(answers).toEqual(['unavailable']);
    expect(request.cancelled).toBe(true);
    vi.useRealTimers();
  });
});

describe('ApiClient, the motorcycles', () => {
  const url = 'http://api.test/api/admin/motorcycles';
  let http: HttpTestingController;
  let api: ApiClient;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: APP_CONFIG, useValue: { apiUrl: 'http://api.test' } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(ApiClient);
  });

  afterEach(() => http.verify());

  it('asks for a page of the motorcycles, with the part of the plate only when there is one', () => {
    const answer = { items: [], page: 2, pageSize: 5, total: 7 };
    const answers: unknown[] = [];

    api.motorcycles(2).subscribe((page) => answers.push(page));
    api.motorcycles(1, 'a&b').subscribe();

    const whole = http.expectOne(`${url}?page=2`);
    expect(whole.request.method).toBe('GET');
    // the shape of every success of the API: the result is in "data" (ADR 0007)
    whole.flush({ success: true, data: answer, message: null, errors: [] });
    http.expectOne(`${url}?page=1&plate=a%26b`).flush({ success: true, data: answer });
    expect(answers).toEqual([answer]);
  });

  it('registers a motorcycle with what was typed', () => {
    const typed = { identifier: 'MOTO-2024', year: 2024, model: 'Model A', plate: ' pqr2s34 ' };

    const answers: unknown[] = [];
    const stored = { ...typed, id: '1', plate: 'PQR2S34' };

    api.registerMotorcycle(typed).subscribe((motorcycle) => answers.push(motorcycle));

    const request = http.expectOne(url);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(typed);
    request.flush({ success: true, data: stored }, { status: 201, statusText: 'Created' });
    expect(answers).toEqual([stored]);
  });

  it('gives up after 30 seconds and cancels the request', () => {
    vi.useFakeTimers();
    const gaveUp: string[] = [];
    api.motorcycles(1).subscribe({ error: () => gaveUp.push('list') });
    api.registerMotorcycle({ identifier: 'a', year: 2024, model: 'b', plate: 'ABC1234' }).subscribe({ error: () => gaveUp.push('register') });
    const requests = http.match(() => true);

    vi.advanceTimersByTime(29_999);
    expect(gaveUp).toEqual([]);
    vi.advanceTimersByTime(1);

    expect(gaveUp).toEqual(['list', 'register']);
    expect(requests.map(({ cancelled }) => cancelled)).toEqual([true, true]);
    vi.useRealTimers();
  });
});

describe('ApiClient, the driver', () => {
  const url = 'http://api.test/api/drivers';
  let http: HttpTestingController;
  let api: ApiClient;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: APP_CONFIG, useValue: { apiUrl: 'http://api.test' } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(ApiClient);
  });

  afterEach(() => http.verify());

  it('asks who is registered and gives the driver', () => {
    const answers: unknown[] = [];

    api.myRegistration().subscribe((driver) => answers.push(driver));

    const request = http.expectOne(`${url}/me`);
    expect(request.request.method).toBe('GET');
    request.flush({ success: true, data: D1, message: null, errors: [] });
    expect(answers).toEqual([D1]);
  });

  it('signs the driver up with what was typed', () => {
    const typed = { name: 'Driver One', cnpj: '12.345.678/0001-95', birthDate: '1990-05-15', cnhNumber: '123.456.789-01', cnhType: 'A' as const };
    const answers: unknown[] = [];

    api.signUp(typed).subscribe((driver) => answers.push(driver));

    const request = http.expectOne(url);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(typed);
    request.flush({ success: true, data: D1, message: 'Driver created successfully', errors: [] }, { status: 201, statusText: 'Created' });
    expect(answers).toEqual([D1]);
  });
});

describe('ApiClient, the photo of the licence', () => {
  const me = 'http://api.test/api/drivers/me';
  const url = `http://api.test/api/drivers/${D1.id}/cnh-image`;
  const file = new File([new Uint8Array(200)], 'cnh.png');
  const stored = { success: true, data: D1, message: 'CNH image updated successfully', errors: [] };
  let http: HttpTestingController;
  let api: ApiClient;
  let told: unknown[];

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: APP_CONFIG, useValue: { apiUrl: 'http://api.test' } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(ApiClient);
    told = [];
  });

  afterEach(() => http.verify());

  const send = () => api.sendLicencePhoto(file).subscribe({ next: (value) => told.push(value), error: () => told.push('gave up') });
  /** Answers who is registered, and gives the request of the photo. */
  const photo = () => {
    http.expectOne(me).flush({ success: true, data: D1, message: null, errors: [] });
    return http.expectOne(url);
  };

  it('reads who is registered and then posts the file to that driver', () => {
    send();
    http.expectNone(url);
    const request = photo();

    expect(request.request.method).toBe('POST');
    expect((request.request.body as FormData).get('file')).toEqual(file);
    // the browser writes it, with the boundary of the parts
    expect(request.request.headers.has('Content-Type')).toBe(false);
    request.flush(stored);
    expect(told).toEqual([D1]);
  });

  it('tells the part of the file already sent, with or with no total, 100 at most', () => {
    send();
    const request = photo();

    request.event({ type: HttpEventType.UploadProgress, loaded: 50, total: 400 });
    request.event({ type: HttpEventType.UploadProgress, loaded: 101 });
    // what was sent counts the envelope of the file too
    request.event({ type: HttpEventType.UploadProgress, loaded: 300, total: 300 });
    request.flush(stored);

    expect(told).toEqual([25, 51, 100, D1]);
  });

  it('gives the photo up after 30 seconds with nothing sent, and not while something is', () => {
    vi.useFakeTimers();
    send();
    const request = photo();

    for (let lap = 1; lap <= 3; lap++) {
      vi.advanceTimersByTime(29_999);
      request.event({ type: HttpEventType.UploadProgress, loaded: 20 * lap });
    }
    expect(told).toEqual([10, 20, 30]);
    vi.advanceTimersByTime(29_999);
    expect(told.length).toBe(3);
    vi.advanceTimersByTime(1);

    expect(told).toEqual([10, 20, 30, 'gave up']);
    expect(request.cancelled).toBe(true);
    vi.useRealTimers();
  });

  it('cancels what is on its way when it is left, the read and the photo', () => {
    send().unsubscribe();
    expect(http.expectOne(me).cancelled).toBe(true);
    http.expectNone(url);

    const sending = send();
    const request = photo();
    sending.unsubscribe();

    expect(request.cancelled).toBe(true);
  });

  it('sends no photo when the read fails, and reads again on the next call', () => {
    send();
    http.expectOne(me).flush({ detail: 'Driver not found' }, { status: 404, statusText: 'Not Found' });
    http.expectNone(url);

    send();
    photo().error(new ProgressEvent('error'));
    send();
    photo().flush(stored);

    expect(told).toEqual(['gave up', 'gave up', D1]);
  });

  it('with a token that ended, renews it on the read and sends one photo with the new one', async () => {
    sessionStorage.clear();
    TestBed.resetTestingModule();
    const provider = new FakeProvider();
    provider.completion = DRIVER;
    provider.renewal = tokensOf('Driver One', ['driver'], 2);
    TestBed.configureTestingModule({ providers: provideApp(provider) });
    await TestBed.inject(Session).complete('/signin/callback');
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(ApiClient);
    send();

    http.expectOne(me).flush(null, { status: 401, statusText: 'Unauthorized' });
    await new Promise((done) => setTimeout(done));
    const request = photo();

    expect(request.request.headers.get('Authorization')).toBe(`Bearer ${(provider.renewal as Tokens).accessToken}`);
    expect(provider.asked.filter((what) => what === 'renew')).toEqual(['renew']);
    request.flush(stored);
    expect(told).toEqual([D1]);
  });
});

describe('ApiClient: what there is to rent', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: APP_CONFIG, useValue: { apiUrl: 'http://api.test' } }],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('gives the plans that are in the envelope', () => {
    const answers: unknown[] = [];

    TestBed.inject(ApiClient).plans().subscribe((plans) => answers.push(plans));
    http.expectOne(PLANS_URL).flush(ok(PLANS));

    expect(answers).toEqual([PLANS]);
  });

  it('asks for a page of the free motorcycles and gives the page in the envelope', () => {
    const answers: unknown[] = [];

    TestBed.inject(ApiClient).availableMotorcycles(2).subscribe((page) => answers.push(page));
    http.expectOne(`${AVAILABLE_URL}?page=2`).flush(ok(pageOf(BIKES.slice(5), 2, 6)));

    expect(answers).toEqual([pageOf(BIKES.slice(5), 2, 6)]);
  });

  it('asks for a page of the rentals of a driver and gives the page in the envelope', () => {
    const answers: unknown[] = [];

    TestBed.inject(ApiClient).rentalsOf('d1', 2).subscribe((page) => answers.push(page));
    http.expectOne('http://api.test/api/rentals/driver/d1?page=2').flush(ok(pageOf([], 2, 0)));

    expect(answers).toEqual([pageOf([], 2, 0)]);
  });

  it('asks for one rental and gives it, with what was written in the address kept as one step of the path', () => {
    const answers: unknown[] = [];

    TestBed.inject(ApiClient).rental('a/b?c').subscribe((rental) => answers.push(rental));
    http.expectOne('http://api.test/api/rentals/a%2Fb%3Fc').flush(ok({ id: 'made' }));

    expect(answers).toEqual([{ id: 'made' }]);
  });

  it('asks for a rental with the motorcycle, the plan and the key, and no date', () => {
    const answers: unknown[] = [];

    TestBed.inject(ApiClient).rent({ motorcycle: BIKES[0], plan: PLANS[1] }, 'key-1').subscribe((rental) => answers.push(rental));
    const request = http.expectOne('http://api.test/api/rentals');
    request.flush(ok({ id: 'made' }), { status: 201, statusText: 'Created' });

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ motorcycleId: BIKES[0].id, plan: 'Days15' });
    expect(request.request.headers.get('Idempotency-Key')).toBe('key-1');
    expect(answers).toEqual([{ id: 'made' }]);
  });

  it('asks what a return would cost, with the date and no key, and gives it', () => {
    const answers: unknown[] = [];

    TestBed.inject(ApiClient).simulateReturn('r/1', '2030-06-14').subscribe((simulation) => answers.push(simulation));
    const request = http.expectOne('http://api.test/api/rentals/r%2F1/simulate-return');
    request.flush(ok({ totalDays: 3 }));

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ returnDate: '2030-06-14' });
    expect(request.request.headers.has('Idempotency-Key')).toBe(false);
    expect(answers).toEqual([{ totalDays: 3 }]);
  });

  it('returns a motorcycle with the date and the key, and gives the rental', () => {
    const answers: unknown[] = [];

    TestBed.inject(ApiClient).returnMotorcycle('r/1', '2030-06-14', 'key-1').subscribe((rental) => answers.push(rental));
    const request = http.expectOne('http://api.test/api/rentals/r%2F1/return');
    request.flush(ok({ id: 'r/1' }));

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ returnDate: '2030-06-14' });
    expect(request.request.headers.get('Idempotency-Key')).toBe('key-1');
    expect(answers).toEqual([{ id: 'r/1' }]);
  });

  it('sends no date when the field is empty, so that the API says that it is required', () => {
    TestBed.inject(ApiClient).simulateReturn('r1', '').subscribe();

    const request = http.expectOne('http://api.test/api/rentals/r1/simulate-return');

    expect(request.request.body).toEqual({});
    request.flush(ok({}));
  });

  it.each<[string, (api: ApiClient) => Observable<unknown>]>([
    ['a simulation', (api) => api.simulateReturn('r1', '2030-06-14')],
    ['a return', (api) => api.returnMotorcycle('r1', '2030-06-14', 'key-1')],
  ])('gives up %s after 30 seconds and cancels the request', (_, ask) => {
    vi.useFakeTimers();
    const errors: unknown[] = [];
    ask(TestBed.inject(ApiClient)).subscribe({ error: (error: unknown) => errors.push(error) });
    const request = http.expectOne(() => true);

    vi.advanceTimersByTime(30_000);
    vi.useRealTimers();

    expect(request.cancelled).toBe(true);
    expect(errors).toHaveLength(1);
  });

  it('after a 401, renews the token once and repeats with the same key', async () => {
    sessionStorage.clear();
    TestBed.resetTestingModule();
    const provider = new FakeProvider();
    provider.completion = DRIVER;
    provider.renewal = tokensOf('Driver One', ['driver'], 2);
    TestBed.configureTestingModule({ providers: provideApp(provider) });
    await TestBed.inject(Session).complete('/signin/callback');
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(ApiClient).rent({ motorcycle: BIKES[0], plan: PLANS[0] }, 'key-1').subscribe();

    http.expectOne('http://api.test/api/rentals').flush(null, { status: 401, statusText: 'Unauthorized' });
    await new Promise((done) => setTimeout(done));
    const repeat = http.expectOne('http://api.test/api/rentals');

    expect(repeat.request.headers.get('Idempotency-Key')).toBe('key-1');
    expect(repeat.request.headers.get('Authorization')).toBe(`Bearer ${(provider.renewal as Tokens).accessToken}`);
    expect(provider.asked.filter((what) => what === 'renew')).toEqual(['renew']);
    repeat.flush(ok({ id: 'made' }));
  });
});
