import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';

import { ApiClient } from '../api/api-client';
import { AreaOf } from './areas';

/** Stands in for a screen until #35 and #36 build it. Its request shows that the token works, is renewed and is refused. */
@Component({
  selector: 'app-area',
  template: `
    <h1>{{ area.title }}</h1>
    <p>This screen is not built yet</p>
    <p role="status">
      @switch (status()) {
        @case (undefined) {
          Asking the API
        }
        @case (0) {
          The API did not answer
        }
        @default {
          The API answered {{ status() }}
        }
      }
    </p>
    <button type="button" class="second" (click)="ask()">Ask the API again</button>
  `,
})
export class Area {
  protected readonly area = inject(ActivatedRoute).snapshot.data as AreaOf;
  protected readonly status = signal<number | undefined>(undefined);

  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    this.ask();
  }

  protected ask(): void {
    this.status.set(undefined);
    this.api
      .statusOf(this.area.reads!)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((status) => this.status.set(status));
  }
}
