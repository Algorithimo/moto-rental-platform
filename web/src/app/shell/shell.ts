import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

import { AREAS } from '../area/areas';
import { Session } from '../auth/session';

/** What surrounds every screen of who is signed in: the name, the menu of the role and "Sign out". */
@Component({
  selector: 'app-shell',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  template: `
    <header class="menu">
      <p class="who">{{ session.person()?.name }}</p>
      <button type="button" class="link" (click)="signOut()">Sign out</button>
      <nav aria-label="Main">
        <ul>
          @for (area of menu(); track area.path) {
            <li>
              <a [routerLink]="'/' + area.path" routerLinkActive ariaCurrentWhenActive="page">{{ area.title }}</a>
            </li>
          }
        </ul>
      </nav>
    </header>
    <div class="screen">
      <router-outlet />
    </div>
  `,
})
export class Shell {
  protected readonly session = inject(Session);
  protected readonly menu = computed(() =>
    AREAS.filter(({ role }) => this.session.person()?.roles.includes(role)),
  );

  private readonly router = inject(Router);

  protected signOut(): void {
    void this.session.signOut();
    void this.router.navigateByUrl('/signed-out');
  }
}
