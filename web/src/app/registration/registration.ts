import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { ApiClient, Driver } from '../api/api-client';

/** What is stored about the driver who is signed in (the prototype, screen "registration"). */
@Component({
  selector: 'app-registration',
  template: `
    <h1>My registration</h1>
    <div class="message busy" role="status">
      <span class="mark" aria-hidden="true"></span>
      <p>Loading your registration</p>
    </div>
  `,
})
export class Registration {
  protected readonly driver = signal<Driver | undefined>(undefined);

  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    this.read();
  }

  protected read(): void {
    this.api
      .myRegistration()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((driver) => this.driver.set(driver));
  }
}
