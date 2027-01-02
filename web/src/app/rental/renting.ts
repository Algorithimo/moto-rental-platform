import { HttpErrorResponse } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { defer, map, Observable, tap } from 'rxjs';

import { ApiClient, Choice, Rental } from '../api/api-client';
import { HAS_RENTAL, said, tellsTheEnd } from './rental-refusals';

export interface Rented {
  rental: Rental;
  /** The answer came to a key that was already sent: it may have been made before this press. */
  repeated: boolean;
}

/** What the driver is about to rent, and the keys of the requests with no end. In the memory of the page only (D290). */
@Injectable({ providedIn: 'root' })
export class Renting {
  /** The number of days of the plan marked on the screen. */
  readonly days = signal(7);
  /** The motorcycle and the plan to confirm. */
  readonly choice = signal<Choice | undefined>(undefined);
  /** One key for each choice whose end is not known (D289). "doubt": some send of it may have rented. */
  private readonly keys = signal<ReadonlyMap<string, { key: string; doubt: boolean }>>(new Map());
  /** Whether some request may have rented and the page does not know (D291). */
  readonly unsure = computed(() => [...this.keys().values()].some(({ doubt }) => doubt));

  private readonly api = inject(ApiClient);

  /**
   * To be called when a return is sent: an active rental to return tells how the requests to rent ended, and a kept key
   * would bring the old rental back for the same motorcycle and plan (D302).
   */
  forget(): void {
    this.keys.set(new Map());
  }

  /** Each subscription is a send, and leaving it keeps the key. */
  rent(choice: Choice): Observable<Rented> {
    const of = `${choice.motorcycle.id} ${choice.plan.plan}`;
    return defer(() => {
      const kept = this.keys().get(of);
      const key = kept?.key ?? crypto.randomUUID();
      const keep = (doubt: boolean) => this.keys.update((keys) => new Map(keys).set(of, { key, doubt }));
      // in doubt from the send on: leaving the screen is not an answer
      keep(true);
      return this.api.rent(choice, key).pipe(
        tap({
          next: () => {
            this.forget();
            this.choice.set(undefined);
          },
          error: (error: unknown) => {
            if (said(error, HAS_RENTAL)) {
              this.forget();
            } else if (tellsTheEnd(error)) {
              this.keys.update((keys) => new Map([...keys].filter(([name]) => name !== of)));
            } else if (error instanceof HttpErrorResponse && error.status === 429) {
              // turned away by the limit before it ran: this send adds no doubt to the ones before
              keep(kept?.doubt ?? false);
            }
          },
        }),
        map((rental) => ({ rental, repeated: kept !== undefined })),
      );
    });
  }
}
