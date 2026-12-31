import { inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';

import { nameIn, Role, rolesIn } from './claims';
import { Failure, IDENTITY_PROVIDER, Tokens } from './identity-provider';

export interface Person {
  name: string;
  roles: Role[];
}

// What sessionStorage keeps, with no token. Not with the prefix "oidc.", whose entries the library removes.
const MARK = 'signed-in';
const ADDRESS = 'return-to';

/** Who is signed in. The tokens are in memory, here and in the adapter, and in no storage (D236). */
@Injectable({ providedIn: 'root' })
export class Session {
  readonly person = signal<Person | null>(null);
  /** The session at the provider, after a sign-out of this page. */
  readonly atProvider = signal<'closed' | 'asking' | 'maybe-open'>('closed');
  /** The person was put out of this page because the provider did not answer a renewal (PA-119). */
  readonly putOut = signal(false);

  private readonly provider = inject(IDENTITY_PROVIDER);
  private readonly router = inject(Router);
  private tokens: Tokens | null = null;
  private renewal: Promise<'renewed' | 'signed-out' | Failure> | null = null;

  get accessToken(): string | undefined {
    return this.tokens?.accessToken;
  }

  /** This tab was signed in, and did not sign out: after a reload the session may be resumed. */
  wasSignedIn(): boolean {
    return sessionStorage.getItem(MARK) !== null;
  }

  /** Where the person goes after the sign-in. */
  keepAddress(url: string): void {
    sessionStorage.setItem(ADDRESS, url);
  }

  /** The address that was kept, once, or the first screen of the role. */
  takeAddress(): string {
    const address = sessionStorage.getItem(ADDRESS);
    sessionStorage.removeItem(ADDRESS);
    return address ?? this.firstScreen();
  }

  firstScreen(): string {
    const roles = this.person()?.roles ?? [];
    if (roles.includes('admin')) {
      return '/motorcycles';
    }
    return roles.includes('driver') ? '/registration' : '/signin/forbidden';
  }

  /** Leads to the provider. False: it does not answer. */
  signIn(): Promise<boolean> {
    return this.wasSignedIn() ? this.provider.resume() : this.provider.signIn();
  }

  async complete(url: string): Promise<'signed-in' | Failure | 'not-asked'> {
    const answer = await this.provider.complete(url);
    if (answer === 'refused') {
      this.end();
    }
    if (typeof answer === 'string') {
      return answer;
    }
    this.accept(answer);
    return 'signed-in';
  }

  /** A new token in the place of the one that was refused. Who asks while a renewal runs waits for that one. */
  async renew(refused: string): Promise<'renewed' | 'signed-out' | Failure> {
    if (this.tokens && this.accessToken !== refused) {
      return 'renewed';
    }
    this.renewal ??= this.askRenewal().finally(() => (this.renewal = null));
    return this.renewal;
  }

  async signOut(): Promise<void> {
    if (!this.tokens) {
      return;
    }
    this.clear();
    this.atProvider.set('asking');
    this.atProvider.set((await this.provider.signOut()) ? 'closed' : 'maybe-open');
  }

  /** Forgets the person in this page. The provider is not told. */
  end(): void {
    this.clear();
    this.provider.forget();
  }

  private clear(): void {
    this.tokens = null;
    this.person.set(null);
    sessionStorage.removeItem(MARK);
    sessionStorage.removeItem(ADDRESS);
  }

  private async askRenewal(): Promise<'renewed' | 'signed-out' | Failure> {
    const before = this.tokens;
    if (!before) {
      return 'signed-out';
    }
    const answer = await this.provider.renew();
    if (this.tokens !== before) {
      return 'signed-out';
    }
    if (typeof answer === 'string') {
      this.end();
      // the token was refused already: with nobody to renew it, the page keeps nothing, and the provider was not told
      if (answer === 'no-answer') {
        this.putOut.set(true);
        this.atProvider.set('maybe-open');
      }
      // from here and not from who asked: its screen may be gone, and its request with it
      void this.router.navigateByUrl(answer === 'refused' ? '/signin/ended' : '/signin/unavailable');
      return answer;
    }
    this.accept(answer);
    return 'renewed';
  }

  private accept(tokens: Tokens): void {
    this.tokens = tokens;
    this.putOut.set(false);
    this.atProvider.set('closed');
    this.person.set({ name: nameIn(tokens.idToken), roles: rolesIn(tokens.accessToken) });
    sessionStorage.setItem(MARK, 'yes');
  }
}
