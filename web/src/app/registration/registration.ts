import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Navigation, Router, RouterLink } from '@angular/router';

import { ApiClient, Driver } from '../api/api-client';
import { sentenceOf } from '../api/refusal';

/** What is stored about the driver who is signed in (the prototype, screen "registration"). */
@Component({
  selector: 'app-registration',
  imports: [DatePipe, RouterLink],
  template: `
    <h1>My registration</h1>
    @if (driver(); as driver) {
      <dl class="facts">
        <div>
          <dt>Name</dt>
          <dd>{{ driver.name }}</dd>
        </div>
        <div>
          <dt>Company number (CNPJ)</dt>
          <dd>{{ companyNumber(driver.cnpj) }}</dd>
        </div>
        <div>
          <dt>Birth date</dt>
          <dd>{{ driver.birthDate | date: 'd MMMM y' }}</dd>
        </div>
        <div>
          <dt>Licence number (CNH)</dt>
          <dd>{{ driver.cnhNumber }}</dd>
        </div>
        <div>
          <dt>Licence category</dt>
          <dd>{{ driver.cnhType }}</dd>
        </div>
      </dl>
      @if (driver.cnhType === 'B') {
        <p>Only A or AB can rent</p>
      }
      @if (driver.cnhImageReceived) {
        <div class="message good" role="status">
          <span class="mark" aria-hidden="true">✓</span>
          <p>Licence photo: received</p>
        </div>
        <div class="actions">
          @if (driver.cnhType !== 'B') {
            <a class="button main" routerLink="/rent">Choose a motorcycle</a>
          }
          <a class="button second" routerLink="/registration/photo">Send another photo</a>
        </div>
      } @else {
        <div class="message warn" role="status">
          <span class="mark" aria-hidden="true">!</span>
          <p>Licence photo: not sent</p>
        </div>
        <div class="actions">
          <a class="button main" routerLink="/registration/photo">Send the photo</a>
        </div>
      }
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
export class Registration {
  protected readonly driver = signal<Driver | undefined>(undefined);

  protected readonly unregistered = signal(false);
  /** Why the read brought nothing. */
  protected readonly failure = signal<string | undefined>(undefined);

  private readonly api = inject(ApiClient);
  private readonly router = inject(Router);
  // after the sign-in the navigation has ended when the shell creates this screen, and with the shell there it has not
  private readonly arrived = signedInBy(this.router.currentNavigation() ?? this.router.lastSuccessfulNavigation());
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    this.read();
  }

  protected companyNumber(digits: string): string {
    return digits.replace(/^(\d{2})(\d{3})(\d{3})(\d{4})(\d{2})$/, '$1.$2.$3/$4-$5');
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
            if (this.arrived) {
              void this.router.navigateByUrl('/registration/sign-up', { replaceUrl: true });
            } else {
              this.unregistered.set(true);
            }
          } else {
            this.failure.set(sentenceOf(error));
          }
        },
      });
  }
}

/** Back and Forward bring the state of a navigation again, and then it is not a sign-in. */
function signedInBy(navigation: Navigation | null): boolean {
  return navigation?.trigger !== 'popstate' && !!navigation?.extras.state?.['signedIn'];
}
