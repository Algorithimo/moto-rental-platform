import { CurrencyPipe, DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CanActivateFn, Router, RouterLink } from '@angular/router';
import { retry, Subscription, throwError, timer } from 'rxjs';

import { ApiClient, Driver } from '../api/api-client';
import { refusalOf, sentenceOf } from '../api/refusal';

import { BUSY, HAS_RENTAL, NOT_AVAILABLE, said, STILL_RUNNING, tellsTheEnd } from './rental-refusals';
import { focusAfterRender } from '../tell/focus';
import { Rented, Renting } from './renting';
import { Unsure } from './unsure';

/** With nothing chosen (a reload, an address typed) there is nothing to confirm. The router puts the list in its place in the history. */
export const somethingChosen: CanActivateFn = () =>
  inject(Renting).choice() ? true : inject(Router).parseUrl('/rent');

/** What is known of a refusal, which chooses what is said under its sentence and the way out. */
type Why = 'has-rental' | 'gone' | 'taken' | 'busy' | 'category-b' | 'no-photo' | 'not-registered' | 'other';

/** "running": the first request is still at work, and the page asks again. "unknown": the page cannot tell how it ended. */
type State =
  | { at: 'form' }
  | { at: 'sending' }
  | { at: 'running' }
  | ({ at: 'done' } & Rented)
  | { at: 'refused'; why: Why; sentence: string }
  | { at: 'unknown'; sentence: string };

/** For 90 seconds, longer than the API keeps the key of a request that died (D292). */
const REPEAT_AFTER = 3000;
const REPEATS = 30;

const NO_ANSWER = 'No answer arrived. Try again: you will not rent twice';

/** What was chosen, to be confirmed, and how the request ended (the prototype, screen "confirm"). */
@Component({
  selector: 'app-confirm',
  imports: [CurrencyPipe, DatePipe, RouterLink, Unsure],
  template: `
    @let at = state();
    <h1 tabindex="-1">{{ at.at === 'done' ? 'Rental confirmed' : 'Check and confirm' }}</h1>
    @switch (at.at) {
      @case ('sending') {
        <div class="message busy" role="status">
          <span class="mark" aria-hidden="true"></span>
          <p>Renting</p>
        </div>
      }
      @case ('running') {
        <div class="message busy" role="status">
          <span class="mark" aria-hidden="true"></span>
          <p>Your first request is still being processed. Trying again in a moment</p>
        </div>
      }
      @case ('done') {
        <div class="message good" role="status">
          <span class="mark" aria-hidden="true">✓</span>
          <p>Rented. It starts {{ at.repeated ? 'on' : 'tomorrow,' }} {{ at.rental.startDate | date: 'd MMMM y' }}</p>
        </div>
      }
      @case ('refused') {
        <div class="message bad" role="alert">
          <span class="mark" aria-hidden="true">!</span>
          <p>{{ at.sentence }}</p>
        </div>
        @switch (at.why) {
          @case ('category-b') {
            <p class="advice">Your licence is of category B.</p>
          }
          @case ('has-rental') {
            <p class="advice">Return that motorcycle before renting another.</p>
          }
          @case ('taken') {
            <p class="advice">{{ renting.unsure() ? '' : 'Someone rented it first. ' }}Nothing was charged.</p>
          }
        }
      }
      @case ('unknown') {
        <div class="message bad" role="alert">
          <span class="mark" aria-hidden="true">!</span>
          <p>{{ at.sentence }}</p>
        </div>
      }
    }
    @if (at.at === 'form' || at.at === 'refused' || at.at === 'unknown') {
      <app-unsure />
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
        @case ('refused') {
          @switch (at.why) {
            @case ('has-rental') {
              <a class="button main" routerLink="/rentals">See my rentals</a>
            }
            @case ('gone') {
              <a class="button main" routerLink="/rent">Choose another motorcycle</a>
            }
            @case ('taken') {
              <a class="button main" routerLink="/rent">Choose another motorcycle</a>
            }
            @case ('busy') {
              <button type="button" class="main" (click)="send()">Try again</button>
              <a class="button second" routerLink="/rent">Choose another motorcycle</a>
            }
            @case ('category-b') {
              <a class="button main" routerLink="/registration">See my registration</a>
            }
            @case ('no-photo') {
              <a class="button main" routerLink="/registration/photo">Send the photo</a>
            }
            @case ('not-registered') {
              <a class="button main" routerLink="/registration/sign-up">Sign up</a>
            }
            @default {
              <a class="button second" routerLink="/rent">Change plan or motorcycle</a>
            }
          }
        }
        @case ('unknown') {
          <button type="button" class="main" (click)="send()">Try again</button>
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
  protected readonly renting = inject(Renting);
  private readonly api = inject(ApiClient);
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
  /** To the title: the button that was pressed closes or goes, and would take the focus with it. */
  private readonly focus = focusAfterRender();

  constructor() {
    this.focus('h1');
  }

  protected send(): void {
    // a second press can arrive before the screen draws the button closed
    if (this.running && !this.running.closed) {
      return;
    }
    this.state.set({ at: 'sending' });
    this.focus('h1');
    this.running = this.renting
      .rent(this.chosen)
      .pipe(
        retry({ count: REPEATS, delay: (error: unknown) => this.repeat(error) }),
        // after the repeats: leaving the screen also ends the wait for the next one
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (rented) => {
          this.state.set({ at: 'done', ...rented });
          this.focus('h1');
        },
        error: (error: HttpErrorResponse) => {
          this.failed(error);
          this.focus('h1');
        },
      });
  }

  /** Only "still running" is asked again by the page itself. */
  private repeat(error: unknown) {
    if (!said(error, STILL_RUNNING)) {
      return throwError(() => error);
    }
    this.state.set({ at: 'running' });
    return timer(REPEAT_AFTER);
  }

  private failed(error: HttpErrorResponse): void {
    // the interceptor and the session lead away from the screen
    if (error.status === 401 || error.status === 403) {
      return;
    }
    if (tellsTheEnd(error)) {
      this.refuse(error);
    } else {
      // after 90 seconds of "still running" the first request has not answered either
      const answered = refusalOf(error).answered && !said(error, STILL_RUNNING);
      this.state.set({ at: 'unknown', sentence: answered ? sentenceOf(error) : NO_ANSWER });
    }
  }

  private refuse(error: HttpErrorResponse): void {
    const why: Why =
      error.status === 404 ? 'gone'
      : said(error, HAS_RENTAL) ? 'has-rental'
      : said(error, NOT_AVAILABLE) ? 'taken'
      : said(error, BUSY) ? 'busy'
      : 'other';
    const sentence = sentenceOf(error);
    this.state.set({ at: 'refused', why, sentence });
    if (why === 'other' && error.status === 409) {
      this.askWhy(sentence);
    }
  }

  /** The registration tells what the sentence of another 409 is about (D293). When it cannot be read, nothing changes. */
  private askWhy(sentence: string): void {
    const tell = (why: Why) => this.state.set({ at: 'refused', why, sentence });
    this.api
      .myRegistration()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ cnhType, cnhImageReceived }: Driver) => tell(cnhType === 'B' ? 'category-b' : cnhImageReceived ? 'other' : 'no-photo'),
        error: (error: HttpErrorResponse) => error.status === 404 && tell('not-registered'),
      });
  }
}
