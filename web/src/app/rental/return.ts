import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

import { FailedRead } from '../tell/failed-read';
import { oneRental } from './one-rental';

/** The driver returns the motorcycle of one rental (the prototype, screen "return"). */
@Component({
  selector: 'app-return',
  imports: [FailedRead, RouterLink],
  template: `
    <h1 tabindex="-1">Return the motorcycle</h1>
    @if (rental()) {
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
export class ReturnRental {
  private readonly one = oneRental();
  protected readonly rental = this.one.rental;
  protected readonly notFound = this.one.notFound;
  protected readonly failure = this.one.failure;
  protected readonly read = this.one.read;
}
