import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { forkJoin, Subscription } from 'rxjs';

import { ApiClient, Motorcycle, Page, Plan } from '../api/api-client';
import { sentenceOf } from '../api/refusal';
import { Pages } from '../list/pages';
import { FailedRead } from '../tell/failed-read';
import { Renting } from './renting';
import { Unsure } from './unsure';

/** The plans and the free motorcycles, for the driver to choose (the prototype, screen "available"). */
@Component({
  selector: 'app-available',
  imports: [CurrencyPipe, DatePipe, FailedRead, Pages, Unsure],
  template: `
    <h1>Choose a plan and a motorcycle</h1>
    <app-unsure />
    @if (failure(); as sentence) {
      <app-failed-read [sentence]="sentence" (again)="read(asked)" />
    } @else if (shown(); as shown) {
      <p class="starts">The rental starts tomorrow, {{ shown.plans[0].startDate | date: 'd MMMM y' }}.</p>
      <fieldset class="plans">
        <legend>1. Plan</legend>
        @for (plan of shown.plans; track plan.plan) {
          <label class="plan">
            <input type="radio" name="plan" [checked]="renting.days() === plan.days" (change)="renting.days.set(plan.days)" />
            <span class="days">{{ plan.days }} days</span>
            <span class="sum">{{ plan.totalAmount | currency: 'BRL' : 'R$ ' }}</span>
            <span class="terms">
              <span>{{ plan.dailyRate | currency: 'BRL' : 'R$ ' }} a day, {{ plan.extraDayCharge | currency: 'BRL' : 'R$ ' }} each extra day</span>
              <span>Early return: {{ plan.earlyReturnPenaltyPercent ? plan.earlyReturnPenaltyPercent + '% of the unused days' : 'no penalty' }}</span>
            </span>
          </label>
        }
      </fieldset>
      <h2>2. Motorcycle</h2>
      @if (shown.page.total === 0) {
        <div class="nothing">
          <p>No motorcycle is free now</p>
          <button type="button" class="second" (click)="again()">Look again</button>
        </div>
      } @else {
        <ul class="cards">
          @for (motorcycle of shown.page.items; track motorcycle.id) {
            <li>
              <span class="plate">{{ motorcycle.plate }}</span>
              <p><strong>{{ motorcycle.model }}</strong><br />{{ motorcycle.year }}</p>
              <button
                type="button"
                class="second"
                [attr.aria-label]="'Choose ' + motorcycle.model + ', ' + motorcycle.plate"
                (click)="choose(motorcycle)"
              >
                Choose
              </button>
            </li>
          }
        </ul>
        <app-pages [page]="shown.page" [counted]="counted()" (turn)="read($event)" />
      }
    } @else {
      <div class="message busy" role="status">
        <span class="mark" aria-hidden="true"></span>
        <p>Loading motorcycles and plans</p>
      </div>
    }
  `,
})
export class Available {
  protected readonly renting = inject(Renting);
  protected readonly shown = signal<{ plans: Plan[]; page: Page<Motorcycle> } | undefined>(undefined);
  protected readonly counted = computed(() => {
    const total = this.shown()?.page.total ?? 0;
    return `${total} ${total === 1 ? 'motorcycle' : 'motorcycles'}`;
  });
  protected readonly failure = signal<string | undefined>(undefined);
  /** The page of the last read, for "Try again". */
  protected asked = 1;

  private running?: Subscription;
  private readonly api = inject(ApiClient);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    this.read(1);
  }

  /** The plans are read with each page: their dates are the ones of the day of the read. */
  protected read(page: number): void {
    this.asked = page;
    this.failure.set(undefined);
    this.running?.unsubscribe();
    this.running = forkJoin({ plans: this.api.plans(), page: this.api.availableMotorcycles(page) })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (answer) => {
          const last = Math.ceil(answer.page.total / answer.page.pageSize);
          // others rented since the page was offered: the last one that exists is read
          if (last > 0 && page > last) {
            this.read(last);
          } else {
            this.shown.set(answer);
          }
        },
        error: (error: unknown) => {
          this.shown.set(undefined);
          this.failure.set(sentenceOf(error));
        },
      });
  }

  protected again(): void {
    this.shown.set(undefined);
    this.read(this.asked);
  }

  protected choose(motorcycle: Motorcycle): void {
    const plan = this.shown()!.plans.find(({ days }) => days === this.renting.days())!;
    this.renting.choice.set({ motorcycle, plan });
    void this.router.navigateByUrl('/rent/confirm');
  }
}
