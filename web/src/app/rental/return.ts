import { CurrencyPipe, DatePipe, formatDate } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, DestroyRef, effect, ElementRef, inject, signal, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { Subscription, timer } from 'rxjs';

import { ApiClient, Rental, Simulation } from '../api/api-client';
import { refusalOf, sentenceOf } from '../api/refusal';
import { FailedRead } from '../tell/failed-read';
import { focusAfterRender } from '../tell/focus';
import { oneRental } from './one-rental';
import { Renting } from './renting';
import { NOT_ACTIVE, said, STILL_RUNNING, tellsTheEnd } from './rental-refusals';
import { repeatWhileStillRunning } from './still-running';

const NO_ANSWER = 'No answer arrived. Try again: the motorcycle will not be returned twice';

/** "refused": the date was not accepted. "failed": the simulation brought nothing. */
type State =
  | { at: 'form' | 'not-active' }
  | { at: 'calculating' }
  | { at: 'amount' | 'confirm' | 'registering' | 'running'; simulation: Simulation }
  | { at: 'unknown'; simulation: Simulation; sentence: string }
  | { at: 'done'; simulation: Simulation; rental: Rental }
  | { at: 'refused'; sentence: string; of: 'simulation' | 'return' }
  | { at: 'failed'; sentence: string };

/** The driver returns the motorcycle of one rental (the prototype, screen "return"). */
@Component({
  selector: 'app-return',
  imports: [CurrencyPipe, DatePipe, FailedRead, RouterLink],
  template: `
    @let at = state();
    <h1 tabindex="-1">{{ title() }}</h1>
    @if (notFound()) {
      <div class="message bad" role="alert">
        <span class="mark" aria-hidden="true">!</span>
        <p>Rental not found</p>
      </div>
      <div class="actions"><a class="button main" routerLink="/rentals">See my rentals</a></div>
    } @else if (rental(); as rental) {
      @if (at.at === 'not-active') {
        <div class="message bad" role="alert">
          <span class="mark" aria-hidden="true">!</span>
          <p>Rental is not active</p>
        </div>
        <p class="ended">It was already returned.</p>
        <div class="actions"><a class="button main" [routerLink]="['/rentals', rental.id]">See the rental</a></div>
      } @else {
      @if (at.at === 'done' || at.at === 'confirm' || at.at === 'registering' || at.at === 'running' || at.at === 'unknown') {
        @let end = at.at === 'done' ? { date: at.rental.returnDate, amount: at.rental.finalAmount } : { date: at.simulation.returnDate, amount: at.simulation.finalAmount };
        @switch (at.at) {
          @case ('done') {
            <div class="message good" role="status">
              <span class="mark" aria-hidden="true">✓</span>
              <p>Returned. {{ end.amount | currency: 'BRL' : 'R$ ' }}. The charge was asked for</p>
            </div>
          }
          @case ('confirm') {
            <p class="question">Return on {{ end.date | date: 'd MMMM y' }} for {{ end.amount | currency: 'BRL' : 'R$ ' }}? It cannot be undone</p>
          }
          @case ('unknown') {
            <div class="message bad" role="alert">
              <span class="mark" aria-hidden="true">!</span>
              <p>{{ at.sentence }}</p>
            </div>
          }
          @default {
            <div class="message busy" role="status">
              <span class="mark" aria-hidden="true"></span>
              <p>{{ at.at === 'running' ? 'Your first request is still being processed. Trying again in a moment' : 'Registering the return' }}</p>
            </div>
          }
        }
        <dl class="facts">
          <div>
            <dt>Return date</dt>
            <dd>{{ end.date | date: 'd MMMM y' }}</dd>
          </div>
          <div>
            <dt>Days used</dt>
            <dd>{{ at.simulation.totalDays }}</dd>
          </div>
          <div class="total">
            <dt>Final amount</dt>
            <dd>{{ end.amount | currency: 'BRL' : 'R$ ' }}</dd>
          </div>
        </dl>
        <div class="actions">
          @if (at.at === 'done') {
            <a class="button main" [routerLink]="['/rentals', rental.id, 'payment']" [replaceUrl]="true">Follow the payment</a>
          } @else {
            <button type="button" class="main" [disabled]="at.at === 'registering' || at.at === 'running'" (click)="send(at.simulation)">{{ at.at === 'unknown' ? 'Try again' : 'Confirm the return' }}</button>
          }
          @if (at.at === 'confirm') {
            <button type="button" class="second" (click)="show({ at: 'amount', simulation: at.simulation })">Go back</button>
          }
        </div>
      } @else {
        <p class="period">Your rental of {{ rental.plan.replace('Days', '') }} days, {{ rental.startDate | date: firstDayOf(rental) }} to {{ rental.expectedEndDate | date: 'd MMMM y' }}.</p>
        @if (at.at === 'calculating') {
          <div class="message busy" role="status">
            <span class="mark" aria-hidden="true"></span>
            <p>Calculating</p>
          </div>
        } @else if (at.at === 'refused' || at.at === 'failed') {
          <div class="message bad" role="alert">
            <span class="mark" aria-hidden="true">!</span>
            <p id="date-message">{{ at.sentence }}</p>
          </div>
          @if (at.at === 'failed') {
            <p class="stored">Nothing was stored</p>
          }
        }
        <div class="field" [class.wrong]="at.at === 'refused'">
          <label for="return-date">Return date</label>
          <input #field id="return-date" type="date" [disabled]="at.at === 'calculating'" [attr.aria-invalid]="at.at === 'refused' || null"
            [attr.aria-describedby]="at.at === 'refused' ? 'date-message' : null" (input)="change($any($event.target).value)" />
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
            <button type="button" class="main" (click)="show({ at: 'confirm', simulation: at.simulation })">Return this motorcycle</button>
          </div>
        } @else if (at.at === 'refused' && at.of === 'return') {
          <div class="actions">
            <button type="button" class="main" (click)="chooseAgain()">Choose the date again</button>
          </div>
        } @else {
          <div class="actions">
            <button type="button" class="main" [disabled]="at.at === 'calculating'" (click)="simulate()">{{ at.at === 'failed' ? 'Try again' : 'See the amount' }}</button>
          </div>
        }
      }
      }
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
  protected readonly title = computed(() => {
    const { at } = this.state();
    if (this.notFound()) {
      return 'Return the motorcycle';
    }
    if (at === 'done') {
      return 'Motorcycle returned';
    }
    return at === 'confirm' || at === 'registering' || at === 'running' || at === 'unknown' ? 'Confirm the return' : 'Return the motorcycle';
  });
  private readonly focus = focusAfterRender();
  private readonly field = viewChild<ElementRef<HTMLInputElement>>('field');
  private running?: Subscription;
  /** Of the return whose end is not known: kept while the screen is open (D301). */
  private key?: string;
  private readonly api = inject(ApiClient);
  private readonly renting = inject(Renting);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly one = oneRental((rental) => {
    this.date.set(suggested(rental));
    if (rental.status !== 'Active') {
      this.state.set({ at: 'not-active' });
    }
  });
  protected readonly rental = this.one.rental;
  protected readonly notFound = this.one.notFound;
  protected readonly failure = this.one.failure;
  protected readonly read = this.one.read;

  constructor() {
    this.focus('h1');
    // written only into a new field: a write while the date is typed would erase a half-typed one, which reads as empty
    effect(() => {
      const field = this.field();
      if (field) {
        field.nativeElement.value = untracked(this.date);
      }
    });
  }

  /** What was said is of the date of before: an amount is never beside another one. */
  protected change(date: string): void {
    this.date.set(date);
    // not "show": the focus stays on the date that is being typed
    this.state.set({ at: 'form' });
  }

  protected simulate(): void {
    this.show({ at: 'calculating' });
    this.api
      .simulateReturn(this.one.id, this.date())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (simulation) => this.show({ at: 'amount', simulation }),
        error: (error: HttpErrorResponse) => this.notSimulated(error),
      });
  }

  private notSimulated(error: HttpErrorResponse): void {
    if (this.answeredForBoth(error)) {
      return;
    }
    const sentence = sentenceOf(error);
    this.show(tellsTheEnd(error) ? { at: 'refused', sentence, of: 'simulation' } : { at: 'failed', sentence });
  }

  private notReturned(error: HttpErrorResponse, simulation: Simulation): void {
    if (tellsTheEnd(error)) {
      this.key = undefined;
    }
    if (this.answeredForBoth(error)) {
      return;
    }
    if (tellsTheEnd(error)) {
      this.show({ at: 'refused', sentence: sentenceOf(error), of: 'return' });
    } else {
      // after 90 seconds of "still running" the first request has not answered either
      const answered = refusalOf(error).answered && !said(error, STILL_RUNNING);
      this.show({ at: 'unknown', simulation, sentence: answered ? sentenceOf(error) : NO_ANSWER });
    }
  }

  /** What a simulation and a return say the same way. */
  private answeredForBoth(error: HttpErrorResponse): boolean {
    // the interceptor and the session lead away from the screen
    if (error.status === 401 || error.status === 403) {
      return true;
    }
    if (said(error, NOT_ACTIVE)) {
      this.show({ at: 'not-active' });
    } else if (error.status === 404) {
      this.one.notFound.set(true);
      this.focus('h1');
    } else {
      return false;
    }
    return true;
  }

  protected send(simulation: Simulation): void {
    // a second press can arrive before the screen draws the button closed
    if (this.running && !this.running.closed) {
      return;
    }
    this.show({ at: 'registering', simulation });
    // before the answer, which can be lost too (D302)
    this.renting.forget();
    this.running = this.api
      .returnMotorcycle(this.one.id, this.date(), (this.key ??= crypto.randomUUID()))
      .pipe(
        repeatWhileStillRunning(() => this.show({ at: 'running', simulation })),
        // after the repeats: leaving the screen also ends the wait for the next one
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (rental) => {
          this.show({ at: 'done', simulation, rental });
          // in the place of this screen in the history, so that Back does not end in a rental that is not active (D328)
          timer(3000)
            .pipe(takeUntilDestroyed(this.destroyRef))
            .subscribe(() => void this.router.navigate(['/rentals', rental.id, 'payment'], { replaceUrl: true }));
        },
        error: (error: HttpErrorResponse) => this.notReturned(error, simulation),
      });
  }

  protected chooseAgain(): void {
    this.state.set({ at: 'form' });
    this.focus('#return-date');
  }

  /** A new state, and the focus on the title: the button that was pressed closes or goes, and would take the focus with it. */
  protected show(state: State): void {
    this.state.set(state);
    this.focus('h1');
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
