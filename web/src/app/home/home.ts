import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { ApiClient, ApiStatus } from '../api/api-client';

@Component({
  selector: 'app-home',
  template: `
    <main>
      <h1>Motorcycle rental</h1>
      <p role="status">
        @switch (status()) {
          @case ('checking') {
            Checking the API
          }
          @case ('available') {
            The API is available
          }
          @case ('unavailable') {
            The API is unavailable now
          }
        }
      </p>
      @if (status() === 'unavailable') {
        <button type="button" class="main" (click)="check()">Try again</button>
      }
    </main>
  `,
})
export class Home {
  protected readonly status = signal<ApiStatus | 'checking'>('checking');

  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    this.check();
  }

  protected check(): void {
    this.status.set('checking');
    this.api
      .health()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((status) => this.status.set(status));
  }
}
