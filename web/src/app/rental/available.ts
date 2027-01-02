import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { forkJoin, Subscription } from 'rxjs';

import { ApiClient, Motorcycle, Page, Plan } from '../api/api-client';
import { askAgain } from '../api/ask-again';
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
      @if (news(); as sentence) {
        <div class="message news" role="status">
          <span class="mark" aria-hidden="true">i</span>
          <p>{{ sentence }}</p>
        </div>
      }
      @if (stopped()) {
        <div class="message bad" role="alert">
          <span class="mark" aria-hidden="true">!</span>
          <p>Live updates stopped. Reconnecting</p>
        </div>
      }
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
  /** What surely left the page shown, kept while the page does not change. */
  protected readonly news = signal<string | undefined>(undefined);
  protected readonly stopped = signal(false);
  /** The page of the last read, for "Try again". */
  protected asked = 1;

  private running?: Subscription;
  private asking?: Subscription;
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
    // a read of the person takes away what was said and the updates of the page before
    this.asking?.unsubscribe();
    this.stopped.set(false);
    this.news.set(undefined);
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
            this.ask(page);
          }
        },
        error: (error: unknown) => {
          this.shown.set(undefined);
          this.failure.set(sentenceOf(error));
        },
      });
  }

  /** Asks again for the page shown, and not for the plans (PA-105): each answer is drawn over the list. */
  private ask(page: number): void {
    this.asking = askAgain(() => this.api.availableMotorcycles(page), this.stopped)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((answer) => this.brought(answer));
  }

  private brought(answer: Page<Motorcycle>): void {
    const last = Math.ceil(answer.total / answer.pageSize);
    // the page shown is gone: the last one that exists is read
    if (last > 0 && this.asked > last) {
      this.read(last);
      return;
    }
    const { plans, page: before } = this.shown()!;
    const same = before.items.length === answer.items.length && before.items.every(({ id }, index) => id === answer.items[index].id);
    if (!same) {
      const left = surelyLeft(before, answer).map(({ plate }) => plate);
      this.news.set(left.length ? `${conjunction.format(left)} ${left.length === 1 ? 'was' : 'were'} just rented and left the list` : undefined);
    }
    this.shown.set({ plans, page: answer });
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

const conjunction = new Intl.ListFormat('en-GB', { type: 'conjunction' });

/**
 * The motorcycles that surely left between two answers of the same page. One that is not on the page may have moved to the page
 * before, when no one that stayed is before it, or to the page after, when no one that stayed is after it and there is one.
 */
function surelyLeft(before: Page<Motorcycle>, now: Page<Motorcycle>): Motorcycle[] {
  const isHere = (id: string) => now.items.some((item) => item.id === id);
  const last = Math.ceil(now.total / now.pageSize);
  const stayedAt = before.items.flatMap((item, index) => (isHere(item.id) ? [index] : []));
  return before.items.filter((item, index) => {
    if (isHere(item.id)) {
      return false;
    }
    const maybeBefore = now.page > 1 && !stayedAt.some((at) => at < index);
    const maybeAfter = now.page < last && !stayedAt.some((at) => at > index);
    return !maybeBefore && !maybeAfter;
  });
}
