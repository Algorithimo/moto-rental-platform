import { Failure, IdentityProvider, Tokens } from './identity-provider';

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

  async complete() {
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
