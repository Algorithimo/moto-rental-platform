import { Injectable, signal } from '@angular/core';

import { Motorcycle, Plan } from '../api/api-client';

/** What the driver is about to rent. In the memory of the page and in no storage (D290). */
@Injectable({ providedIn: 'root' })
export class Renting {
  /** The number of days of the plan marked on the screen. */
  readonly days = signal(7);
  /** The motorcycle and the plan to confirm. */
  readonly choice = signal<{ motorcycle: Motorcycle; plan: Plan } | undefined>(undefined);
}
