import { CurrencyPipe, DatePipe, formatDate } from '@angular/common';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';

import { ApiClient, Rental, Simulation } from '../api/api-client';
import { FailedRead } from '../tell/failed-read';
import { oneRental } from './one-rental';

type State = { at: 'form' } | { at: 'calculating' } | { at: 'amount'; simulation: Simulation };

/** The driver returns the motorcycle of one rental (the prototype, screen "return"). */
@Component({
  selector: 'app-return',
  imports: [CurrencyPipe, DatePipe, FailedRead, RouterLink],
  template: `
    <h1 tabindex="-1">Return the motorcycle</h1>
    @if (rental(); as rental) {
      <p class="period">Your rental of {{ rental.plan.replace('Days', '') }} days, {{ rental.startDate | date: firstDayOf(rental) }} to {{ rental.expectedEndDate | date: 'd MMMM y' }}.</p>
      @let at = state();
      @if (at.at === 'calculating') {
        <div class="message busy" role="status">
          <span class="mark" aria-hidden="true"></span>
          <p>Calculating</p>
        </div>
      }
      <div class="field">
        <label for="return-date">Return date</label>
        <input id="return-date" type="date" [value]="date()" [disabled]="at.at === 'calculating'" (input)="change($any($event.target).value)" />
      </div>
      <p class="hint">You can return the motorcycle from today up to the expected end or, if that day has passed, only today. For any other day the amount is only an estimate.</p>
      @if (at.at === 'amount') {
        <p class="said">{{ at.simulation.message }}</p>
        <dl class="facts">
          <div>
            <dt>Return date</dt>
            <dd>{{ at.simulation.returnDate | date: 'd MMMM y' }}</dd>
          </div>
          <div>
            <dt>Days used</dt>
            <dd>{{ at.simulation.totalDays }}</dd>
          </div>
          <div>
            <dt>Days charged</dt>
            <dd>{{ at.simulation.baseAmount | currency: 'BRL' : 'R$ ' }}</dd>
          </div>
          <div>
            <dt>Penalty</dt>
            <dd>{{ at.simulation.penaltyAmount | currency: 'BRL' : 'R$ ' }}</dd>
          </div>
          <div>
            <dt>Extra days</dt>
            <dd>{{ at.simulation.additionalAmount | currency: 'BRL' : 'R$ ' }}</dd>
          </div>
          <div class="total">
            <dt>Final amount</dt>
            <dd>{{ at.simulation.finalAmount | currency: 'BRL' : 'R$ ' }}</dd>
          </div>
        </dl>
        <div class="actions">
          <button type="button" class="main">Return this motorcycle</button>
        </div>
      } @else {
        <div class="actions">
          <button type="button" class="main" [disabled]="at.at === 'calculating'" (click)="simulate()">See the amount</button>
        </div>
      }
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
  protected readonly state = signal<State>({ at: 'form' });
  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly one = oneRental((rental) => this.date.set(suggested(rental)));
  protected readonly rental = this.one.rental;
  protected readonly notFound = this.one.notFound;
  protected readonly failure = this.one.failure;
  protected readonly read = this.one.read;

  protected change(date: string): void {
    this.date.set(date);
  }

  protected simulate(): void {
    this.state.set({ at: 'calculating' });
    this.api
      .simulateReturn(this.one.id, this.date())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((simulation) => this.state.set({ at: 'amount', simulation }));
  }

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
