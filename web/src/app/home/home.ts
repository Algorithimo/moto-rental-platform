import { Component, inject, signal } from '@angular/core';

import { ApiClient, ApiStatus } from '../api/api-client';

@Component({
  selector: 'app-home',
  template: `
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
      <button type="button">Try again</button>
    }
  `,
})
export class Home {
  protected readonly status = signal<ApiStatus | 'checking'>('checking');

  constructor() {
    inject(ApiClient)
      .health()
      .subscribe((status) => this.status.set(status));
  }
}
