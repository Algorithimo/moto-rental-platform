import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { Failure, Tokens } from '../auth/identity-provider';
import { FakeProvider } from '../auth/testing';
import { API, openedAt } from './testing';

/** The list is being read, its token is refused, and the renewal of it has no answer yet. */
async function renewing() {
  const provider = new FakeProvider();
  let arrive: (answer: Tokens | Failure) => void = () => undefined;
  provider.renewal = new Promise((resolve) => (arrive = resolve));
  const screen = await openedAt('/motorcycles', provider);
  const request = screen.http.expectOne(`${API}?page=1`);
  return {
    ...screen,
    refuseToken: () => request.flush({}, { status: 401, statusText: 'Unauthorized' }),
    async renewalSays(answer: Failure) {
      arrive(answer);
      await new Promise((resolve) => setTimeout(resolve));
      await screen.harness.fixture.whenStable();
      screen.harness.detectChanges();
    },
  };
}

const LEFT: [Failure, string, string][] = [
  ['no-answer', '/signin/unavailable', 'Sign-in is unavailable now. Try again later'],
  ['refused', '/signin/ended', 'Your session ended. Sign in again'],
];

describe('a session that ends after the screen that asked for the renewal is gone', () => {
  afterEach(() => vi.useRealTimers());

  it.each(LEFT)('the screen is left, and the renewal answers %s: the sign-in is shown', async (answer, address, sentence) => {
    const screen = await renewing();
    screen.refuseToken();
    await screen.press('Register a motorcycle', 'a');

    await screen.renewalSays(answer);

    expect(TestBed.inject(Router).url).toBe(address);
    expect(screen.said('[role="alert"]')[0]).toBe(sentence);
  });

  it('the limit of time cancels the request, and the renewal is refused after it: the sign-in is shown', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const screen = await renewing();
    screen.refuseToken();
    await vi.advanceTimersByTimeAsync(30_000);

    await screen.renewalSays('refused');

    expect(TestBed.inject(Router).url).toBe('/signin/ended');
  });
});
