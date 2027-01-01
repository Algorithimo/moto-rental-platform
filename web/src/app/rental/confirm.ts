import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CanActivateFn, Router, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';

import { Rented, Renting } from './renting';

/** With nothing chosen (a reload, an address typed) there is nothing to confirm. The router puts the list in its place in the history. */
export const somethingChosen: CanActivateFn = () =>
  inject(Renting).choice() ? true : inject(Router).parseUrl('/rent');

type State = { at: 'form' } | { at: 'sending' } | ({ at: 'done' } & Rented);

/** What was chosen, to be confirmed, and how the request ended (the prototype, screen "confirm"). */
@Component({
  selector: 'app-confirm',
  imports: [CurrencyPipe, DatePipe, RouterLink],
  template: `
    @let at = state();
    <h1>{{ at.at === 'done' ? 'Rental confirmed' : 'Check and confirm' }}</h1>
    @switch (at.at) {
      @case ('sending') {
        <div class="message busy" role="status">
          <span class="mark" aria-hidden="true"></span>
          <p>Renting</p>
        </div>
      }
      @case ('done') {
        <div class="message good" role="status">
          <span class="mark" aria-hidden="true">✓</span>
          <p>Rented. It starts {{ at.repeated ? 'on' : 'tomorrow,' }} {{ at.rental.startDate | date: 'd MMMM y' }}</p>
        </div>
      }
    }
    @let summary = shown();
    <div class="bike">
      <span class="plate">{{ summary.plate }}</span>
      <p><strong>{{ summary.model }}</strong><br />{{ chosen.motorcycle.year }}</p>
    </div>
    <dl class="facts">
      <div>
        <dt>Plan</dt>
        <dd>{{ chosen.plan.days }} days</dd>
      </div>
      <div>
        <dt>Starts</dt>
        <dd>{{ summary.startDate | date: 'd MMMM y' }}</dd>
      </div>
      <div>
        <dt>Expected end</dt>
        <dd>{{ summary.expectedEndDate | date: 'd MMMM y' }}</dd>
      </div>
      <div>
        <dt>A day</dt>
        <dd>{{ summary.dailyRate | currency: 'BRL' : 'R$ ' }}</dd>
      </div>
      <div class="total">
        <dt>Total</dt>
        <dd>{{ summary.totalAmount | currency: 'BRL' : 'R$ ' }}</dd>
      </div>
    </dl>
    <div class="actions">
      @switch (at.at) {
        @case ('done') {
          <a class="button main" routerLink="/rentals">See my rentals</a>
        }
        @default {
          <button type="button" class="main" [disabled]="at.at !== 'form'" (click)="send()">Confirm the rental</button>
          @if (at.at === 'form') {
            <a class="button second" routerLink="/rent">Change plan or motorcycle</a>
          }
        }
      }
    </div>
  `,
})
export class Confirm {
  private readonly renting = inject(Renting);
  private readonly destroyRef = inject(DestroyRef);

  /** Kept here: the service forgets the choice once it is rented. The guard of the route saw that there is one. */
  protected readonly chosen = this.renting.choice()!;
  protected readonly state = signal<State>({ at: 'form' });
  /** What is about to be rented, or what was: the answer tells what is stored. */
  protected readonly shown = computed(() => {
    const state = this.state();
    if (state.at === 'done') {
      return { ...state.rental, model: state.rental.motorcycleModel, plate: state.rental.motorcyclePlate };
    }
    const { motorcycle, plan } = this.chosen;
    return { ...plan, model: motorcycle.model, plate: motorcycle.plate };
  });

  private running?: Subscription;

  protected send(): void {
    // a second press can arrive before the screen draws the button closed
    if (this.running && !this.running.closed) {
      return;
    }
    this.state.set({ at: 'sending' });
    this.running = this.renting
      .rent(this.chosen)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: (rented) => this.state.set({ at: 'done', ...rented }) });
  }
}
