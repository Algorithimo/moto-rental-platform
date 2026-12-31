import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';

import { Session } from '../auth/session';

const BUTTONS = {
  start: 'Sign in',
  unavailable: 'Try again',
  ended: 'Sign in',
  forbidden: 'Sign in with another account',
  'signed-out': 'Sign in again',
};

/** The states of the sign-in that the application draws, one for each address (the prototype, screen "signin"). */
@Component({
  selector: 'app-sign-in',
  host: { '(window:pageshow)': 'shown()' },
  template: `
    <main>
      <h1>Rent a motorcycle by the day</h1>
      @if (leaving()) {
        <p class="message busy" role="status">Signing you in</p>
      } @else {
        @switch (state) {
          @case ('start') {
            <p>Sign in to choose a motorcycle, follow your rentals or manage the fleet.</p>
          }
          @case ('unavailable') {
            <p class="message bad" role="alert">Sign-in is unavailable now. Try again later</p>
            @if (session.putOut()) {
              <p role="status">You were signed out</p>
            }
          }
          @case ('ended') {
            <p class="message bad" role="alert">Your session ended. Sign in again</p>
          }
          @case ('forbidden') {
            <p class="message bad" role="alert">Your account may not open this page</p>
            <p>Sign in with an account that may open it.</p>
          }
          @case ('signed-out') {
            <p class="message good" role="status">You signed out</p>
          }
        }
      }
      @if (state === 'signed-out' ? session.atProvider() === 'maybe-open' : state === 'unavailable' && session.putOut()) {
        <p class="message warn" role="alert">
          The sign-in service did not answer, so your session there may still be open. On a shared computer, close the browser
        </p>
      }
      <button type="button" class="main" [disabled]="leaving() || session.atProvider() === 'asking'" (click)="press()">
        {{ button }}
      </button>
    </main>
  `,
})
export class SignIn {
  protected readonly session = inject(Session);
  protected readonly state = inject(ActivatedRoute).snapshot.data['state'] as keyof typeof BUTTONS;
  protected readonly button = BUTTONS[this.state];
  /** Until the browser leaves, and off again when it brings the page back ("pageshow"), as it was left. */
  protected readonly leaving = signal(false);

  private readonly router = inject(Router);

  /** No guard runs for a page that the browser kept and brings back. */
  protected shown(): void {
    this.leaving.set(false);
    if (['signed-out', 'ended'].includes(this.state) && this.session.wasSignedIn()) {
      void this.press();
    }
  }

  protected async press(): Promise<void> {
    if (this.state === 'forbidden') {
      // Otherwise the provider would sign the same person in again
      void this.session.signOut();
      await this.router.navigateByUrl('/signed-out');
      return;
    }
    this.leaving.set(true);
    if (!(await this.session.signIn())) {
      this.leaving.set(false);
      await this.router.navigateByUrl('/signin/unavailable');
    }
  }
}
