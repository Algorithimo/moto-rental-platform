import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';

import { Renting } from './renting';

/** Said while some request to rent may have rented and the page does not know (D291). */
@Component({
  selector: 'app-unsure',
  imports: [RouterLink],
  template: `
    @if (renting.unsure()) {
      <div class="message warn unsure" role="status">
        <span class="mark" aria-hidden="true">!</span>
        <p>We do not know how your last request to rent ended. You may have a rental already. <a routerLink="/rentals">My rentals</a></p>
      </div>
    }
  `,
})
export class Unsure {
  protected readonly renting = inject(Renting);
}
