import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { routes } from '../app.routes';
import { APP_CONFIG } from '../config/app-config';
import { authInterceptor } from './auth.interceptor';
import { Failure, IDENTITY_PROVIDER, IdentityProvider, Tokens } from './identity-provider';

/** A token with this content, for the tests. It is built when the test runs: none is written in a file. */
export function token(claims: object): string {
  return [{ alg: 'none' }, claims, 'signature'].map((part) => base64Url(JSON.stringify(part))).join('.');
}

function base64Url(text: string): string {
  return btoa(String.fromCharCode(...new TextEncoder().encode(text)))
    .replaceAll('+', '-')
    .replaceAll('/', '_')
    .replaceAll('=', '');
}

export function tokensOf(name: string, roles: string[], lap = 1): Tokens {
  return { accessToken: token({ roles, lap }), idToken: token({ name }) };
}

export const ADMIN = tokensOf('Admin One', ['admin']);
export const DRIVER = tokensOf('Driver One', ['driver']);

/** An identity provider that answers what the test says, and counts what it was asked. */
export class FakeProvider implements IdentityProvider {
  asked: string[] = [];
  answers = true;
  completion: Tokens | Failure | 'not-asked' = ADMIN;
  renewal: Promise<Tokens | Failure> | Tokens | Failure = 'refused';

  signIn = () => this.trip('sign-in');
  resume = () => this.trip('resume');
  signOut = () => this.trip('sign-out');

  forget() {
    this.asked.push('forget');
  }

  async complete(url: string): Promise<Tokens | Failure | 'not-asked'> {
    void url;
    this.asked.push('complete');
    return this.completion;
  }

  async renew() {
    this.asked.push('renew');
    return this.renewal;
  }

  private async trip(what: string) {
    this.asked.push(what);
    return this.answers;
  }
}

/** The routes of the application, with a provider and an API that answer what the test says. */
export function provideApp(provider: FakeProvider) {
  return [
    provideRouter(routes),
    provideHttpClient(withInterceptors([authInterceptor])),
    provideHttpClientTesting(),
    { provide: APP_CONFIG, useValue: { apiUrl: 'http://api.test', issuer: 'http://provider.test' } },
    { provide: IDENTITY_PROVIDER, useValue: provider },
  ];
}
