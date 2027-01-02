import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

/** A person who signed in and is not a driver yet. */
@Component({
  selector: 'app-not-registered',
  imports: [RouterLink],
  template: `
    <div class="nothing">
      <p>You are not registered as a driver yet</p>
      <a class="button main" routerLink="/registration/sign-up">Sign up</a>
    </div>
  `,
})
export class NotRegistered {}
