import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';

import { ApiClient, Rental } from '../api/api-client';
import { sentenceOf } from '../api/refusal';

/** The read of the rental of the address, for the screens of one rental. To be called where the screen is created. */
export function oneRental(drawn: (rental: Rental) => void = () => undefined) {
  const id: string = inject(ActivatedRoute).snapshot.params['id'];
  const api = inject(ApiClient);
  const destroyRef = inject(DestroyRef);
  const rental = signal<Rental | undefined>(undefined);
  const notFound = signal(false);
  const failure = signal<string | undefined>(undefined);

  const read = () => {
    failure.set(undefined);
    api
      .rental(id)
      .pipe(takeUntilDestroyed(destroyRef))
      .subscribe({
        next: (answer) => {
          rental.set(answer);
          drawn(answer);
        },
        error: (error: unknown) => {
          // 404: no such rental, or one of another driver. 400: what is in the address is not an id
          if (error instanceof HttpErrorResponse && (error.status === 404 || error.status === 400)) {
            notFound.set(true);
          } else {
            failure.set(sentenceOf(error));
          }
        },
      });
  };
  read();
  return { id, rental, notFound, failure, read };
}
