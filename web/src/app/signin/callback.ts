import { Component, inject } from '@angular/core';
import { Router } from '@angular/router';

import { Session } from '../auth/session';

/** Where the provider sends the person back to. Its address, which has the code, does not stay in the history. */
@Component({
  selector: 'app-callback',
  template: `
    <main>
      <h1>Rent a motorcycle by the day</h1>
      <p class="message busy" role="status">Signing you in</p>
      <button type="button" class="main" disabled>Sign in</button>
    </main>
  `,
})
export class Callback {
  private readonly session = inject(Session);
  private readonly router = inject(Router);

  constructor() {
    void this.finish();
  }

  private async finish(): Promise<void> {
    const answer = await this.session.complete(this.router.url);
    const address = {
      'signed-in': () => this.session.takeAddress(),
      refused: () => '/signin/ended',
      'no-answer': () => '/signin/unavailable',
      'not-asked': () => '/',
    }[answer]();
    // "signedIn" tells My registration that the person did not choose to open it (D266)
    await this.router.navigateByUrl(address, { replaceUrl: true, state: { signedIn: true } });
  }
}
