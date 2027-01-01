import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, ElementRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';

import { ApiClient, Driver } from '../api/api-client';
import { sentenceOf } from '../api/refusal';

/** The photo of the licence (the prototype, screen "photo"). */
@Component({
  selector: 'app-licence-photo',
  imports: [RouterLink],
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
    } @else if (unregistered()) {
      <div class="nothing">
        <p>You are not registered as a driver yet</p>
        <a class="button main" routerLink="/registration/sign-up">Sign up</a>
      </div>
    } @else if (failure()) {
      <div class="message bad" role="alert">
        <span class="mark" aria-hidden="true">!</span>
        <p>{{ failure() }}</p>
      </div>
      <div class="actions"><button type="button" class="main" (click)="read()">Try again</button></div>
    } @else {
      <div class="message busy" role="status">
        <span class="mark" aria-hidden="true"></span>
        <p>Loading your registration</p>
      </div>
    }
  `,
})
export class LicencePhoto {
  protected readonly driver = signal<Driver | undefined>(undefined);

  protected readonly unregistered = signal(false);
  /** Why the read brought nothing. */
  protected readonly failure = signal<string | undefined>(undefined);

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
    this.failure.set(undefined);
    this.api
      .myRegistration()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (driver) => this.driver.set(driver),
        error: (error: unknown) => {
          if (error instanceof HttpErrorResponse && error.status === 404) {
            this.unregistered.set(true);
          } else {
            this.failure.set(sentenceOf(error));
          }
        },
      });
  }
}
