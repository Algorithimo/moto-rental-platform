import { Component, DestroyRef, ElementRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { ApiClient, Driver } from '../api/api-client';

/** The photo of the licence (the prototype, screen "photo"). */
@Component({
  selector: 'app-licence-photo',
  template: `
    <h1 tabindex="-1">Photo of your licence</h1>
    @if (driver(); as driver) {
      @if (driver.cnhImageReceived) {
        <p>We have a photo. A new one takes its place</p>
      } @else {
        <div class="message good" role="status">
          <span class="mark" aria-hidden="true">✓</span>
          <p>You are registered. Send the photo of your licence: without it you cannot rent</p>
        </div>
      }
      <div class="drop">
        <button type="button" class="main" (click)="choose()">Choose the photo</button>
        <p class="hint">PNG, BMP or JPEG, up to 5 MB</p>
      </div>
      <input #picker type="file" accept=".png,.bmp,.jpg,.jpeg" hidden />
    }
  `,
})
export class LicencePhoto {
  protected readonly driver = signal<Driver | undefined>(undefined);

  private readonly picker = viewChild<ElementRef<HTMLInputElement>>('picker');
  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    this.read();
  }

  protected choose(): void {
    this.picker()!.nativeElement.click();
  }

  protected read(): void {
    this.api
      .myRegistration()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((driver) => this.driver.set(driver));
  }
}
