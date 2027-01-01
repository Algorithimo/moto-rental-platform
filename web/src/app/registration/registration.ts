import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { Navigation, Router, RouterLink } from '@angular/router';

import { registrationRead } from './registration-read';

/** What is stored about the driver who is signed in (the prototype, screen "registration"). */
@Component({
  selector: 'app-registration',
  imports: [DatePipe, RouterLink],
  template: `
    <h1>My registration</h1>
    @if (mine.driver(); as driver) {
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
    } @else if (mine.unregistered()) {
      <div class="nothing">
        <p>You are not registered as a driver yet</p>
        <a class="button main" routerLink="/registration/sign-up">Sign up</a>
      </div>
    } @else if (mine.failure()) {
      <div class="message bad" role="alert">
        <span class="mark" aria-hidden="true">!</span>
        <p>{{ mine.failure() }}</p>
      </div>
      <div class="actions"><button type="button" class="main" (click)="mine.read()">Try again</button></div>
    } @else {
      <div class="message busy" role="status">
        <span class="mark" aria-hidden="true"></span>
        <p>Loading your registration</p>
      </div>
    }
  `,
})
export class Registration {
  private readonly router = inject(Router);
  // after the sign-in the navigation has ended when the shell creates this screen, and with the shell there it has not
  private readonly arrived = signedInBy(this.router.currentNavigation() ?? this.router.lastSuccessfulNavigation());
  protected readonly mine = registrationRead(
    this.arrived ? () => void this.router.navigateByUrl('/registration/sign-up', { replaceUrl: true }) : undefined,
  );

  protected companyNumber(digits: string): string {
    return digits.replace(/^(\d{2})(\d{3})(\d{3})(\d{4})(\d{2})$/, '$1.$2.$3/$4-$5');
  }
}

/** Back and Forward bring the state of a navigation again, and then it is not a sign-in. */
function signedInBy(navigation: Navigation | null): boolean {
  return navigation?.trigger !== 'popstate' && !!navigation?.extras.state?.['signedIn'];
}
