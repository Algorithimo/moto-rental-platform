import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-not-found',
  imports: [RouterLink],
  template: `
    <main>
      <h1>Page not found</h1>
      <p><a routerLink="/">Go to the home page</a></p>
    </main>
  `,
})
export class NotFound {}
