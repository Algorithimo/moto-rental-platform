import { InjectionToken } from '@angular/core';

export interface Tokens {
  accessToken: string;
  idToken: string;
}

/** "refused": the provider said no. "no-answer": it did not say, so asking again later may work. */
export type Failure = 'refused' | 'no-answer';

/** What the page needs of an identity provider. The first two and the last lead the browser away from the page. */
export interface IdentityProvider {
  /** Sends the person to sign in. False: the provider does not answer and the page was not left. */
  signIn(): Promise<boolean>;
  /** The same, for who has a session at the provider: it shows no page, and refuses when there is no session. */
  resume(): Promise<boolean>;
  /** Exchanges the code of the address that the person came back to. "not-asked": this tab did not ask for it. */
  complete(url: string): Promise<Tokens | Failure | 'not-asked'>;
  renew(): Promise<Tokens | Failure>;
  /** Drops what is kept to renew. The provider is not told. */
  forget(): void;
  /** Ends the session at the provider, whose address takes the ID token. False: it does not answer, so the session there may still be open. */
  signOut(): Promise<boolean>;
}

export const IDENTITY_PROVIDER = new InjectionToken<IdentityProvider>('IDENTITY_PROVIDER');
