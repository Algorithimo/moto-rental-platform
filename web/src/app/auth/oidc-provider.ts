import {
  ErrorResponse,
  InMemoryWebStorage,
  OidcMetadata,
  RedirectParams,
  User,
  UserManager,
  WebStorageStateStore,
} from 'oidc-client-ts';

import { Failure, IdentityProvider, Tokens } from './identity-provider';

const DOCUMENT_LIMIT = 5_000;
const EXCHANGE_LIMIT = 10_000;
/** The errors by which a provider says no. Any other is a provider that did not answer the question. */
const REFUSALS = ['login_required', 'interaction_required', 'access_denied', 'invalid_grant'];

/**
 * The port over oidc-client-ts, the only file that imports it (D237).
 * Each operation has a UserManager of its own, thrown away at its end: what arrives after the limit of time, or after the
 * sign-out, stays in one that nobody reads, and the document of the provider is never an old one.
 */
export class OidcProvider implements IdentityProvider {
  private user: User | null = null;

  constructor(
    private readonly issuer: string,
    private readonly origin: string,
    /** Leaves the page, which stays in the history of the browser or not. */
    private readonly go: (url: string, how: 'assign' | 'replace') => void,
  ) {}

  signIn(): Promise<boolean> {
    return this.leave((manager) => manager.signinRedirect());
  }

  resume(): Promise<boolean> {
    // The page that is left has nothing on it: Back must not stop there
    return this.leave((manager) => manager.signinRedirect({ prompt: 'none', redirectMethod: 'replace' }));
  }

  async complete(url: string): Promise<Tokens | Failure | 'not-asked'> {
    const answer = new URL(url, this.origin).searchParams;
    const manager = this.manager();
    // The library answers this and an unreadable answer of the provider with the same error
    const asked = await manager.settings.stateStore.get(answer.get('state') ?? '');
    if (!asked || !(answer.has('code') || answer.has('error'))) {
      return 'not-asked';
    }
    return this.exchange(manager, () => manager.signinRedirectCallback(url));
  }

  async renew(): Promise<Tokens | Failure> {
    const user = this.user;
    // Without a refresh token the library would open a frame, which the policy of the page refuses
    if (!user?.refresh_token) {
      return 'refused';
    }
    const manager = this.manager();
    await manager.storeUser(user);
    return this.exchange(manager, () => manager.signinSilent());
  }

  forget(): void {
    this.user = null;
  }

  async signOut(): Promise<boolean> {
    const user = this.user;
    this.user = null;
    return this.leave(async (manager) => {
      await manager.storeUser(user);
      await manager.signoutRedirect();
    });
  }

  private async exchange(manager: UserManager, ask: () => Promise<User | null>): Promise<Tokens | Failure> {
    const before = this.user;
    try {
      const user = await within(EXCHANGE_LIMIT, ask());
      if (this.user !== before || !user?.id_token) {
        return 'refused';
      }
      this.user = user;
      return { accessToken: user.access_token, idToken: user.id_token };
    } catch (error) {
      return error instanceof ErrorResponse && REFUSALS.includes(error.error ?? '') ? 'refused' : 'no-answer';
    }
  }

  /** Asks first whether the provider is there: without it the browser would show an error page of its own (D238). */
  private async leave(trip: (manager: UserManager) => Promise<void>): Promise<boolean> {
    try {
      const metadata = await within(DOCUMENT_LIMIT, this.document());
      await trip(this.manager(metadata));
      return true;
    } catch {
      return false;
    }
  }

  private async document(): Promise<Partial<OidcMetadata>> {
    const response = await fetch(`${this.issuer}/.well-known/openid-configuration`, { cache: 'no-store' });
    if (!response.ok) {
      throw new Error(`the provider answered ${response.status}`);
    }
    return response.json();
  }

  private manager(metadata?: Partial<OidcMetadata>): UserManager {
    return new UserManager(
      {
        authority: this.issuer,
        metadata,
        client_id: 'moto-rental-web',
        redirect_uri: `${this.origin}/signin/callback`,
        post_logout_redirect_uri: `${this.origin}/signed-out`,
        stateStore: new WebStorageStateStore({ store: sessionStorage }),
        userStore: new WebStorageStateStore({ store: new InMemoryWebStorage() }),
        automaticSilentRenew: false,
      },
      {
        // The navigator of the library waits for the browser to bring the page back; this one only leaves
        prepare: async (params) => ({
          navigate: async ({ url }) => {
            this.go(url, (params as RedirectParams).redirectMethod ?? 'assign');
            return { url };
          },
          close: () => undefined,
        }),
        callback: async () => undefined,
      },
    );
  }
}

/** The library stops its clock when the headers arrive; this limit is for the whole answer. */
async function within<T>(ms: number, answer: Promise<T>): Promise<T> {
  let timer: ReturnType<typeof setTimeout> | undefined;
  const limit = new Promise<never>((_, reject) => {
    timer = setTimeout(() => reject(new Error(`no answer in ${ms} ms`)), ms);
  });
  try {
    return await Promise.race([answer, limit]);
  } finally {
    clearTimeout(timer);
  }
}
