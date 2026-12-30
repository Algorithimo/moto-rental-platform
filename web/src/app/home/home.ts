import { Component, inject } from '@angular/core';

import { ApiClient } from '../api/api-client';

@Component({
  selector: 'app-home',
  template: `
    <h1>Motorcycle rental</h1>
    <p role="status">Checking the API</p>
  `,
})
export class Home {
  constructor() {
    inject(ApiClient).health().subscribe();
  }
}
