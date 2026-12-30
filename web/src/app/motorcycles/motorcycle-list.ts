import { Component, inject } from '@angular/core';

import { ApiClient } from '../api/api-client';

/** The fleet, for the administrator (the prototype, screen "fleet"). */
@Component({
  selector: 'app-motorcycle-list',
  template: `
    <h1>Motorcycles</h1>
    <div class="message busy" role="status">
      <span class="mark" aria-hidden="true"></span>
      <p>Loading the motorcycles</p>
    </div>
  `,
})
export class MotorcycleList {
  private readonly api = inject(ApiClient);

  constructor() {
    this.api.motorcycles(1).subscribe();
  }
}
