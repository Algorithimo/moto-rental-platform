import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { Choice } from '../api/api-client';
import { APP_CONFIG } from '../config/app-config';
import { ok } from '../motorcycles/testing';
import { Renting } from './renting';
import { BIKES, PLANS } from './testing';

const URL = 'http://api.test/api/rentals';
const CHOICE: Choice = { motorcycle: BIKES[0], plan: PLANS[0] };
const OTHER_MOTORCYCLE: Choice = { motorcycle: BIKES[1], plan: PLANS[0] };
const OTHER_PLAN: Choice = { motorcycle: BIKES[0], plan: PLANS[1] };

const STILL_RUNNING = 'The first request with this Idempotency-Key is still running. Try again in a moment';
const HAS_RENTAL = 'Driver already has an active rental';

type Answer = (request: ReturnType<HttpTestingController['expectOne']>) => void;
const refusal = (status: number, detail: string): Answer => (request) => request.flush({ title: 'Refused', status, detail }, { status, statusText: 'Refused' });

/** The errors are what these tests send: what they ask about is the key. */
const ignore = () => undefined;

describe('Renting, the keys', () => {
  let http: HttpTestingController;
  let renting: Renting;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: APP_CONFIG, useValue: { apiUrl: 'http://api.test' } }],
    });
    http = TestBed.inject(HttpTestingController);
    renting = TestBed.inject(Renting);
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  /** Presses for this choice, and gives the request that left. */
  function send(choice = CHOICE) {
    const subscription = renting.rent(choice).subscribe({ error: ignore });
    const request = http.expectOne(URL);
    return { request, subscription, key: request.request.headers.get('Idempotency-Key')! };
  }

  const lost: Answer = (request) => request.error(new ProgressEvent('error'));

  it('uses the same key again for a choice whose end it does not know, and another for another choice', () => {
    const first = send();
    lost(first.request);

    const again = send();
    lost(again.request);
    const motorcycle = send(OTHER_MOTORCYCLE);
    lost(motorcycle.request);
    const plan = send(OTHER_PLAN);
    lost(plan.request);

    expect(first.key).toMatch(/^[0-9a-f-]{36}$/);
    expect(again.key).toBe(first.key);
    expect(new Set([first.key, motorcycle.key, plan.key]).size).toBe(3);
    expect(renting.unsure()).toBe(true);
  });

  it.each<[string, boolean, Answer]>([
    ['201', false, (request) => request.flush(ok({}), { status: 201, statusText: 'Created' })],
    ['400', false, refusal(400, 'Invalid rental plan')],
    ['404', false, refusal(404, 'Motorcycle not found')],
    ['409', false, refusal(409, 'Motorcycle is not available')],
    ['422', false, refusal(422, 'This Idempotency-Key was already used with another request. Use a new key for a new request')],
    ['409 still running', true, refusal(409, STILL_RUNNING)],
    ['429', true, refusal(429, 'Too many requests. Try again in 30 seconds')],
    ['500', true, refusal(500, 'An error occurred while processing your request')],
    ['no answer', true, lost],
  ])('after %s, keeps the key: %s', (name, kept, answer) => {
    const first = send();
    answer(first.request);

    // the limit turned the request away before it ran: nothing is in doubt
    expect(renting.unsure()).toBe(kept && name !== '429');
    const second = send();
    expect(second.key === first.key).toBe(kept);
    lost(second.request);
  });

  it('keeps the doubt of a request with no answer through a 429 of the next one', () => {
    lost(send().request);

    refusal(429, 'Too many requests. Try again in 30 seconds')(send().request);

    expect(renting.unsure()).toBe(true);
  });

  it('keeps the key when the time is over', () => {
    vi.useFakeTimers();
    const first = send();

    vi.advanceTimersByTime(30_000);

    expect(first.request.cancelled).toBe(true);
    const second = send();
    expect(second.key).toBe(first.key);
    lost(second.request);
  });

  it('keeps the key when the request is left', () => {
    const first = send();

    first.subscription.unsubscribe();

    expect(renting.unsure()).toBe(true);
    const second = send();
    expect(second.key).toBe(first.key);
    lost(second.request);
  });

  it.each<[string, Answer]>([
    ['a rental', (request) => request.flush(ok({}), { status: 201, statusText: 'Created' })],
    ['"already has a rental"', refusal(409, HAS_RENTAL)],
  ])('forgets every key after %s', (_, answer) => {
    const first = send(OTHER_MOTORCYCLE);
    lost(first.request);

    answer(send().request);

    expect(renting.unsure()).toBe(false);
    const again = send(OTHER_MOTORCYCLE);
    expect(again.key).not.toBe(first.key);
    lost(again.request);
  });

  it('forgets every key and the doubt when a return is sent (D302)', () => {
    const first = send();
    lost(first.request);

    renting.forget();

    expect(renting.unsure()).toBe(false);
    const again = send();
    expect(again.key).not.toBe(first.key);
    lost(again.request);
  });

  it('forgets the choice once it is rented, and keeps it after a refusal', () => {
    renting.choice.set(CHOICE);

    refusal(409, HAS_RENTAL)(send().request);
    expect(renting.choice()).toEqual(CHOICE);
    send().request.flush(ok({}), { status: 201, statusText: 'Created' });

    expect(renting.choice()).toBeUndefined();
  });

  it('says of an answer whether it came by a repeat', () => {
    const repeated: boolean[] = [];
    const press = () => {
      renting.rent(CHOICE).subscribe({ next: (answer) => repeated.push(answer.repeated), error: ignore });
      return http.expectOne(URL);
    };

    press().flush(ok({}), { status: 201, statusText: 'Created' });
    lost(press());
    press().flush(ok({}), { status: 201, statusText: 'Created' });

    expect(repeated).toEqual([false, true]);
  });
});
