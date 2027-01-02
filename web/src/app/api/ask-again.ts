import { WritableSignal } from '@angular/core';
import { catchError, EMPTY, Observable, repeat, switchMap, tap, timer } from 'rxjs';

/** From one answer to the next question. A choice of step 1 (PA-105), not measured. */
const ASK_EVERY = 5_000;

/** Asks again for as long as the screen listens. A question that brings nothing only tells it, and the next one is asked. */
export function askAgain<T>(question: () => Observable<T>, stopped: WritableSignal<boolean>): Observable<T> {
  return timer(ASK_EVERY).pipe(
    switchMap(question),
    tap(() => stopped.set(false)),
    catchError(() => {
      stopped.set(true);
      return EMPTY;
    }),
    repeat(),
  );
}
