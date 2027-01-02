import { retry, throwError, timer } from 'rxjs';

import { said, STILL_RUNNING } from './rental-refusals';

/** For 90 seconds, longer than the API keeps the key of a request that died (D292). */
const REPEAT_AFTER = 3000;
const REPEATS = 30;

/** Only "still running" is asked again by the page itself, with the same request; "running" is told before each wait. */
export function repeatWhileStillRunning<T>(running: () => void) {
  return retry<T>({
    count: REPEATS,
    delay: (error: unknown) => {
      if (!said(error, STILL_RUNNING)) {
        return throwError(() => error);
      }
      running();
      return timer(REPEAT_AFTER);
    },
  });
}
