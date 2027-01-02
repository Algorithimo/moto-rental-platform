import { CurrencyPipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Subscription, takeWhile, timer } from 'rxjs';

import { ApiClient, Rental } from '../api/api-client';
import { askAgain } from '../api/ask-again';
import { FailedRead } from '../tell/failed-read';
import { focusAfterRender } from '../tell/focus';
import { oneRental } from './one-rental';

const STOPPED = 'Live updates stopped. Reconnecting; the state will be read again';
const LATE = 'The confirmation has not arrived. The rental stays waiting for payment';

/** The payment of a rental returned, which the API confirms later (the prototype, screens "payment-*"). */
@Component({
  selector: 'app-payment',
  imports: [CurrencyPipe, FailedRead, RouterLink],
  template: `
    <h1 tabindex="-1">Payment of the rental</h1>
    @if (rental(); as rental) {
      @if (notice(); as notice) {
        <div class="message {{ notice.tone }}" [attr.role]="notice.tone === 'bad' ? 'alert' : 'status'">
          <span class="mark" aria-hidden="true">{{ notice.mark }}</span>
          <p>{{ notice.text }}</p>
        </div>
      }
      @if (rental.paymentStatus) {
        <p class="amount">{{ rental.finalAmount | currency: 'BRL' : 'R$ ' }}</p>
        <p class="simulated">Simulated payment: no real money moves</p>
      } @else {
        <p>No charge was asked for this rental</p>
      }
      @if (rental.paymentStatus !== 'Waiting') {
        <div class="actions"><a class="button second" [routerLink]="['/rentals', rental.id]">See the rental</a></div>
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
export class Payment {
  private readonly focus = focusAfterRender();
  private readonly stopped = signal(false);
  private readonly late = signal(false);
  private running?: Subscription;
  private lateTimer?: Subscription;
  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly one = oneRental((rental) => this.ask(rental));
  protected readonly rental = this.one.rental;
  protected readonly notFound = this.one.notFound;
  protected readonly failure = this.one.failure;
  protected readonly read = this.one.read;
  /** "Stopped" is said before "late", and "late" only while the charge is waited for. */
  protected readonly notice = computed(() => {
    const status = this.rental()?.paymentStatus;
    if (status === 'Paid') {
      return { tone: 'good', mark: '✓', text: 'Payment confirmed' };
    }
    if (status === 'Refused') {
      return { tone: 'bad', mark: '!', text: 'Payment refused' };
    }
    if (status !== 'Waiting') {
      return undefined;
    }
    if (this.stopped()) {
      return { tone: 'bad', mark: '!', text: STOPPED };
    }
    if (this.late()) {
      return { tone: 'bad', mark: '!', text: LATE };
    }
    return { tone: 'busy', mark: '', text: 'Waiting for payment' };
  });

  constructor() {
    this.focus('h1');
  }

  /** Asks again only while the charge is waited for or was refused: a good event may still pay a refused one (ADR 0012). */
  private ask(rental: Rental): void {
    // 60 seconds from the first read shown, past the three repeats of the provider (D327)
    this.lateTimer ??= timer(60_000)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.late.set(true));
    this.running?.unsubscribe();
    this.stopped.set(false);
    if (rental.paymentStatus !== 'Waiting' && rental.paymentStatus !== 'Refused') {
      return;
    }
    this.running = askAgain(() => this.api.rental(this.one.id), this.stopped)
      .pipe(
        takeWhile(({ paymentStatus }) => paymentStatus === 'Waiting' || paymentStatus === 'Refused', true),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((answer) => this.one.rental.set(answer));
  }
}
