import { CurrencyPipe, DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { switchMap } from 'rxjs';

import { ApiClient, Page, Rental } from '../api/api-client';
import { sentenceOf } from '../api/refusal';
import { Pages } from '../list/pages';
import { FailedRead } from '../tell/failed-read';
import { NotRegistered } from '../tell/not-registered';

/** The rentals of the driver who is signed in, newest first (the prototype, screen "rentals"). */
@Component({
  selector: 'app-rentals',
  imports: [CurrencyPipe, DatePipe, FailedRead, NotRegistered, Pages, RouterLink],
  template: `
    <h1>My rentals</h1>
    @if (failure(); as sentence) {
      <app-failed-read [sentence]="sentence" (again)="read(asked)" />
    } @else if (unregistered()) {
      <app-not-registered />
    } @else if (page(); as page) {
      @if (page.total === 0) {
        <div class="nothing">
          <p>You have no rental yet</p>
          <a class="button main" routerLink="/rent">Choose a motorcycle</a>
        </div>
      } @else {
        <ul class="cards">
          @for (rental of page.items; track rental.id) {
            <li class="rental">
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
                @if (rental.status === 'Completed') {
                  <div>
                    <dt>Returned</dt>
                    <dd>{{ rental.returnDate | date: 'd MMMM y' }}</dd>
                  </div>
                  <div>
                    <dt>Charged</dt>
                    <dd>{{ rental.finalAmount | currency: 'BRL' : 'R$ ' }}</dd>
                  </div>
                }
              </dl>
              @if (rental.status === 'Active') {
                <a class="button second" [routerLink]="['/rentals', rental.id]">Open this rental</a>
              }
            </li>
          }
        </ul>
        <app-pages [page]="page" [counted]="counted()" (turn)="read($event)" />
      }
    } @else {
      <div class="message busy" role="status">
        <span class="mark" aria-hidden="true"></span>
        <p>Loading your rentals</p>
      </div>
    }
  `,
})
export class Rentals {
  protected readonly page = signal<Page<Rental> | undefined>(undefined);
  protected readonly counted = computed(() => {
    const total = this.page()?.total ?? 0;
    return `${total} ${total === 1 ? 'rental' : 'rentals'}`;
  });
  protected readonly unregistered = signal(false);
  protected readonly failure = signal<string | undefined>(undefined);
  /** The page of the last read, for "Try again". */
  protected asked = 1;

  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    this.read(1);
  }

  /** Who is registered is read with each page: the list is asked by the id of the driver. */
  protected read(page: number): void {
    this.asked = page;
    this.page.set(undefined);
    this.failure.set(undefined);
    this.api
      .myRegistration()
      .pipe(
        switchMap(({ id }) => this.api.rentalsOf(id, page)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (answer) => this.page.set(answer),
        error: (error: unknown) => {
          // 404: nobody is registered as a driver for who signed in
          if (error instanceof HttpErrorResponse && error.status === 404) {
            this.unregistered.set(true);
          } else {
            this.failure.set(sentenceOf(error));
          }
        },
      });
  }
}
