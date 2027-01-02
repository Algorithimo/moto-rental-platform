import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

import { FailedRead } from '../tell/failed-read';
import { oneRental } from './one-rental';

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
      @if (rental.status !== 'Active') {
        @switch (rental.paymentStatus) {
          @case ('Paid') {
            <div class="message good" role="status">
              <span class="mark" aria-hidden="true">✓</span>
              <p>Payment confirmed</p>
            </div>
          }
          @case ('Refused') {
            <div class="message bad" role="alert">
              <span class="mark" aria-hidden="true">!</span>
              <p>Payment refused</p>
            </div>
          }
          @case ('Waiting') {
            <p class="payment">Waiting for payment</p>
          }
        }
      }
      <div class="actions">
        @if (rental.status === 'Active') {
          <a class="button main" [routerLink]="['/rentals', rental.id, 'return']">Return this motorcycle</a>
        } @else {
          @if (rental.paymentStatus === 'Waiting') {
            <a class="button main" [routerLink]="['/rentals', rental.id, 'payment']">Follow the payment</a>
          }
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
  private readonly one = oneRental();
  protected readonly rental = this.one.rental;
  protected readonly notFound = this.one.notFound;
  protected readonly failure = this.one.failure;
  protected readonly read = this.one.read;
}
