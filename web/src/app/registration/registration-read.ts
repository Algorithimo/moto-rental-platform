import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { ApiClient, Driver } from '../api/api-client';
import { sentenceOf } from '../api/refusal';

/**
 * Who is registered, which each of the three screens asks when it opens. To be called where a screen is created. With
 * neither `driver`, `unregistered` nor `failure`, the read is running.
 */
export function registrationRead(whenUnregistered?: () => void) {
  const api = inject(ApiClient);
  const destroyRef = inject(DestroyRef);
  const driver = signal<Driver | undefined>(undefined);
  const unregistered = signal(false);
  /** Why the read brought nothing. */
  const failure = signal<string | undefined>(undefined);

  const read = (): void => {
    failure.set(undefined);
    api
      .myRegistration()
      .pipe(takeUntilDestroyed(destroyRef))
      .subscribe({
        next: (answer) => driver.set(answer),
        error: (error: unknown) => {
          if (!(error instanceof HttpErrorResponse) || error.status !== 404) {
            failure.set(sentenceOf(error));
          } else if (whenUnregistered) {
            whenUnregistered();
          } else {
            unregistered.set(true);
          }
        },
      });
  };
  read();

  return { driver, unregistered, failure, read };
}
