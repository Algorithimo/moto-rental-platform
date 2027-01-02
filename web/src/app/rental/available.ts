import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { forkJoin, of, Subscription, switchMap } from 'rxjs';

import { ApiClient, Motorcycle, Page, Plan } from '../api/api-client';
import { askAgain } from '../api/ask-again';
import { sentenceOf } from '../api/refusal';
import { Pages } from '../list/pages';
import { FailedRead } from '../tell/failed-read';
import { Renting } from './renting';
import { Unsure } from './unsure';

const conjunction = new Intl.ListFormat('en-GB', { type: 'conjunction' });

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
  /** The page asked for: the one read, or the one answered when the page shown was gone. Its questions and "Try again" use it. */
  protected asked = 1;

  /** The read of the person or, after it, the questions about the page shown. */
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
    // a read of the person takes away what was said
    this.stopped.set(false);
    this.news.set(undefined);
    this.running = forkJoin({ plans: this.api.plans(), page: this.api.availableMotorcycles(page) })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (answer) => {
          const last = lastPage(answer.page);
          // others rented since the page was offered: the last one that exists is read
          if (last > 0 && page > last) {
            this.read(last);
          } else {
            this.shown.set(answer);
            this.ask();
          }
        },
        error: (error: unknown) => {
          this.shown.set(undefined);
          this.failure.set(sentenceOf(error));
        },
      });
  }

  /** Asks again for the page shown, and not for the plans (PA-105): each answer is drawn over the list. */
  private ask(): void {
    this.running = askAgain(
      () =>
        this.api.availableMotorcycles(this.asked).pipe(
          // the page shown is gone: the question is of the last one that exists, and its failure is a question with no answer
          switchMap((answer) => {
            const last = lastPage(answer);
            return last > 0 && this.asked > last ? this.api.availableMotorcycles(last) : of(answer);
          }),
        ),
      this.stopped,
    )
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((answer) => this.brought(answer));
  }

  private brought(answer: Page<Motorcycle>): void {
    const { plans, page: before } = this.shown()!;
    // two answers of one page are compared; another page is drawn without the warning
    if (answer.page !== before.page) {
      this.news.set(undefined);
    } else if (idsOf(before) !== idsOf(answer)) {
      const left = surelyLeft(before, answer).map(({ plate }) => plate);
      this.news.set(left.length ? `${conjunction.format(left)} ${left.length === 1 ? 'was' : 'were'} just rented and left the list` : undefined);
    }
    this.asked = answer.page;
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

const lastPage = ({ total, pageSize }: Page<unknown>) => Math.ceil(total / pageSize);

const idsOf = ({ items }: Page<Motorcycle>) => items.map(({ id }) => id).join();

/**
 * The motorcycles that surely left between two answers of the same page. One that is not on the page may only have moved: to the
 * page before, unless this is the first page or one that stayed is before it; to the page after, unless this is the last page or
 * one that stayed is after it.
 */
function surelyLeft(before: Page<Motorcycle>, now: Page<Motorcycle>): Motorcycle[] {
  const here = now.items.map(({ id }) => id);
  const stayed = before.items.map(({ id }) => here.includes(id));
  return before.items.filter(
    (_, index) =>
      !stayed[index] &&
      (now.page === 1 || stayed.slice(0, index).includes(true)) &&
      (now.page >= lastPage(now) || stayed.slice(index + 1).includes(true)),
  );
}
