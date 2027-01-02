import { CurrencyPipe, DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';

import { ApiClient, Rental } from '../api/api-client';
import { sentenceOf } from '../api/refusal';
import { FailedRead } from '../tell/failed-read';

/** One rental of the driver, by its address (the prototype, screen "rental"). */
@Component({
  selector: 'app-rental',
  imports: [CurrencyPipe, DatePipe, FailedRead, RouterLink],
  template: `
    <h1>Your rental</h1>
    @if (rental(); as rental) {
      <div class="bike">
        <span class="plate">{{ rental.motorcyclePlate }}</span>
        <p>
          <strong>{{ rental.motorcycleModel }}</strong><br />
          <span class="status" [class.active]="rental.status === 'Active'">{{ rental.status }}</span>
        </p>
      </div>
      <dl class="facts">
        <div>
          <dt>Plan</dt>
          <dd>{{ rental.plan.replace('Days', '') }} days</dd>
        </div>
        <div>
          <dt>Starts</dt>
          <dd>{{ rental.startDate | date: 'd MMMM y' }}</dd>
        </div>
        <div>
          <dt>Expected end</dt>
          <dd>{{ rental.expectedEndDate | date: 'd MMMM y' }}</dd>
        </div>
        @if (rental.status === 'Active') {
          <div>
            <dt>A day</dt>
            <dd>{{ rental.dailyRate | currency: 'BRL' : 'R$ ' }}</dd>
          </div>
          <div class="total">
            <dt>Total of the plan</dt>
            <dd>{{ rental.totalAmount | currency: 'BRL' : 'R$ ' }}</dd>
          </div>
        } @else {
          <div>
            <dt>Returned</dt>
            <dd>{{ rental.returnDate | date: 'd MMMM y' }}</dd>
          </div>
          <div>
            <dt>Penalty</dt>
            <dd>{{ rental.penaltyAmount | currency: 'BRL' : 'R$ ' }}</dd>
          </div>
          <div>
            <dt>Extra days</dt>
            <dd>{{ rental.additionalAmount | currency: 'BRL' : 'R$ ' }}</dd>
          </div>
          <div class="total">
            <dt>Charged</dt>
            <dd>{{ rental.finalAmount | currency: 'BRL' : 'R$ ' }}</dd>
          </div>
        }
      </dl>
      <div class="actions">
        @if (rental.status === 'Active') {
          <a class="button main" [routerLink]="['/rentals', rental.id, 'return']">Return this motorcycle</a>
        } @else {
          <a class="button second" routerLink="/rentals">Back to my rentals</a>
        }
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
export class RentalView {
  protected readonly rental = signal<Rental | undefined>(undefined);
  protected readonly notFound = signal(false);
  protected readonly failure = signal<string | undefined>(undefined);

  private readonly id: string = inject(ActivatedRoute).snapshot.params['id'];
  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    this.read();
  }

  protected read(): void {
    this.failure.set(undefined);
    this.api
      .rental(this.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (rental) => this.rental.set(rental),
        error: (error: unknown) => {
          // 404: no such rental, or one of another driver. 400: what is in the address is not an id
          if (error instanceof HttpErrorResponse && (error.status === 404 || error.status === 400)) {
            this.notFound.set(true);
          } else {
            this.failure.set(sentenceOf(error));
          }
        },
      });
  }
}
