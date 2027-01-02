import { DatePipe, formatDate } from '@angular/common';
import { Component, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { Rental } from '../api/api-client';
import { FailedRead } from '../tell/failed-read';
import { oneRental } from './one-rental';

/** The driver returns the motorcycle of one rental (the prototype, screen "return"). */
@Component({
  selector: 'app-return',
  imports: [DatePipe, FailedRead, RouterLink],
  template: `
    <h1 tabindex="-1">Return the motorcycle</h1>
    @if (rental(); as rental) {
      <p class="period">Your rental of {{ rental.plan.replace('Days', '') }} days, {{ rental.startDate | date: firstDayOf(rental) }} to {{ rental.expectedEndDate | date: 'd MMMM y' }}.</p>
      <div class="field">
        <label for="return-date">Return date</label>
        <input id="return-date" type="date" [value]="date()" />
      </div>
      <p class="hint">You can return the motorcycle from today up to the expected end or, if that day has passed, only today. For any other day the amount is only an estimate.</p>
      <div class="actions">
        <button type="button" class="main">See the amount</button>
      </div>
    } @else if (notFound()) {
      <div class="message bad" role="alert">
        <span class="mark" aria-hidden="true">!</span>
        <p>Rental not found</p>
      </div>
      <div class="actions"><a class="button main" routerLink="/rentals">See my rentals</a></div>
    } @else if (failure(); as sentence) {
      <app-failed-read [sentence]="sentence" (again)="read()" />
    } @else {
      <div class="message busy" role="status">
        <span class="mark" aria-hidden="true"></span>
        <p>Loading the rental</p>
      </div>
    }
  `,
})
export class ReturnRental {
  protected readonly date = signal('');
  private readonly one = oneRental((rental) => this.date.set(suggested(rental)));
  protected readonly rental = this.one.rental;
  protected readonly notFound = this.one.notFound;
  protected readonly failure = this.one.failure;
  protected readonly read = this.one.read;

  /** The month and the year of the start are said only when the end has another (the prototype, "11 to 18 June 2030"). */
  protected firstDayOf({ startDate, expectedEndDate }: Rental): string {
    if (startDate.slice(0, 7) === expectedEndDate.slice(0, 7)) {
      return 'd';
    }
    return startDate.slice(0, 4) === expectedEndDate.slice(0, 4) ? 'd MMMM' : 'd MMMM y';
  }
}

/** A suggestion that the person can change: the page copies no rule of dates (D299). */
function suggested(rental: Rental): string {
  const today = formatDate(Date.now(), 'yyyy-MM-dd', 'en-US');
  const start = rental.startDate.slice(0, 10);
  return today > start ? today : start;
}
