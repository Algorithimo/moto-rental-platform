import { OidcProvider } from './oidc-provider';
import { token } from './testing';

const issuer = 'http://provider.test/realms/r';
const document = {
  issuer,
  authorization_endpoint: `${issuer}/auth`,
  token_endpoint: `${issuer}/token`,
  end_session_endpoint: `${issuer}/logout`,
};
const claims = { sub: 'person-1', name: 'Admin One' };
const given = (lap: number, refresh = true) => ({
  access_token: token({ sub: 'person-1', roles: ['admin'], lap }),
  id_token: token({ ...claims, lap }),
  ...(refresh && { refresh_token: token({ refresh: lap }) }),
  token_type: 'Bearer',
  expires_in: 300,
  scope: 'openid',
});

type Answer = () => Response | Promise<Response>;
const json =
  (body: unknown, status = 200): Answer =>
  () =>
    new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } });
const networkError: Answer = () => Promise.reject(new TypeError('Failed to fetch'));
const silence: Answer = () => new Promise(() => undefined);
const endlessBody: Answer = () =>
  new Response(new ReadableStream({ start: (body) => body.enqueue(new TextEncoder().encode('{')) }), {
    headers: { 'Content-Type': 'application/json' },
  });
const page = (status: number): Answer => () =>
  new Response('<!doctype html><title>Bad gateway</title>', { status, headers: { 'Content-Type': 'text/html' } });

/** What the provider answers when it did not refuse, but gave no usable answer either. */
const noAnswers: [string, Answer][] = [
  ['an error 500 in JSON', json({ error: 'unknown_error' }, 500)],
  ['an error 502 with a page', page(502)],
  ['a network error', networkError],
  ['10 seconds of silence', silence],
  ['a body that never ends', endlessBody],
];

describe('OidcProvider', () => {
  let onDocument: Answer;
  let onToken: Answer;
  let sent: { url: string; form: Record<string, string> }[];
  let trips: URL[];
  let left: ('assign' | 'replace')[];
  let provider: OidcProvider;

  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    onDocument = json(document);
    onToken = json(given(1));
    sent = [];
    trips = [];
    left = [];
    vi.stubGlobal('fetch', async (url: string, init?: RequestInit) => {
      if (url.endsWith('/.well-known/openid-configuration')) {
        return onDocument();
      }
      sent.push({ url, form: Object.fromEntries(init?.body as URLSearchParams) });
      return onToken();
    });
    provider = new OidcProvider(issuer, 'http://page.test', (url, how) => {
      trips.push(new URL(url));
      left.push(how);
    });
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
    expect(window.document.querySelector('iframe')).toBeNull();
  });

  /** The address that the provider sends the person back to, for the last trip. */
  const back = (answer = 'code=the-code') =>
    `/signin/callback?${answer}&state=${trips.at(-1)?.searchParams.get('state')}`;
  const signIn = async (tokens = given(1)) => {
    onToken = json(tokens);
    await provider.signIn();
    await provider.complete(back());
    sent.length = 0;
  };
  /** The answer, with the clock moved until the limits are over. */
  const afterTheLimit = async <T>(ask: () => Promise<T>, ms: number): Promise<T | 'still waiting'> => {
    vi.useFakeTimers();
    let answer: T | 'still waiting' = 'still waiting';
    void ask().then((value) => (answer = value));
    await vi.advanceTimersByTimeAsync(ms);
    return answer;
  };

  it('sends the person to the provider with the code flow, a PKCE challenge S256 and the callback address', async () => {
    expect(await provider.signIn()).toBe(true);

    expect(trips).toHaveLength(1);
    expect(left).toEqual(['assign']);
    expect(trips[0].origin + trips[0].pathname).toBe(document.authorization_endpoint);
    expect(Object.fromEntries(trips[0].searchParams)).toEqual({
      client_id: 'moto-rental-web',
      response_type: 'code',
      scope: 'openid',
      redirect_uri: 'http://page.test/signin/callback',
      code_challenge_method: 'S256',
      code_challenge: expect.stringMatching(/^[\w-]{43}$/),
      state: expect.stringMatching(/.{16,}/),
    });
  });

  it('a resume asks the provider to show no page, and leaves no empty page in the history', async () => {
    expect(await provider.resume()).toBe(true);

    expect(left).toEqual(['replace']);
    expect(trips[0].searchParams.get('prompt')).toBe('none');
    expect(trips[0].searchParams.get('code_challenge_method')).toBe('S256');
  });

  it.each([
    ['a network error', networkError],
    ['an error 500', json({ error: 'unknown_error' }, 500)],
    ['a page', page(200)],
    ['5 seconds of silence', silence],
    ['a body that never ends', endlessBody],
  ])('does not leave the page when the provider does not answer: %s', async (_, answer) => {
    onDocument = answer;

    expect(await afterTheLimit(() => provider.signIn(), 5000)).toBe(false);
    expect(trips).toEqual([]);
  });

  it('asks again each time whether the provider answers', async () => {
    expect(await provider.signIn()).toBe(true);
    onDocument = networkError;

    expect(await provider.signIn()).toBe(false);
    expect(trips).toHaveLength(1);
  });

  it('exchanges the code with its proof, and leaves nothing of the flow stored', async () => {
    await provider.signIn();
    expect(sessionStorage.length).toBe(1);

    expect(await provider.complete(back())).toEqual({
      accessToken: given(1).access_token,
      idToken: given(1).id_token,
    });

    expect(sent).toEqual([
      {
        url: document.token_endpoint,
        form: {
          grant_type: 'authorization_code',
          client_id: 'moto-rental-web',
          redirect_uri: 'http://page.test/signin/callback',
          code: 'the-code',
          code_verifier: expect.stringMatching(/.{43,}/),
        },
      },
    ]);
    const hash = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(sent[0].form['code_verifier']));
    const challenge = btoa(String.fromCharCode(...new Uint8Array(hash))).replaceAll('+', '-').replaceAll('/', '_');
    expect(trips[0].searchParams.get('code_challenge')).toBe(challenge.replaceAll('=', ''));
    expect(sessionStorage).toHaveLength(0);
  });

  it('refuses a code that this tab did not ask for, and exchanges nothing', async () => {
    await provider.signIn();

    expect(await provider.complete('/signin/callback?code=the-code&state=of-another-tab')).toBe('not-asked');
    expect(await provider.complete('/signin/callback?code=the-code')).toBe('not-asked');
    expect(await provider.complete('/signin/callback')).toBe('not-asked');
    expect(sent).toEqual([]);

    await provider.complete(back());
    expect(await provider.complete(back())).toBe('not-asked');
    expect(sent).toHaveLength(1);
  });

  it.each(['login_required', 'interaction_required', 'access_denied'])(
    'tells a refusal of the provider from a provider that does not answer: %s is a refusal',
    async (error) => {
      await provider.signIn();

      expect(await provider.complete(back(`error=${error}`))).toBe('refused');
      expect(sent).toEqual([]);
    },
  );

  it('tells a refusal of the provider from a provider that does not answer: invalid_grant is a refusal', async () => {
    await provider.signIn();
    onToken = json({ error: 'invalid_grant' }, 400);

    expect(await provider.complete(back())).toBe('refused');
  });

  it('tells a refusal of the provider from a provider that does not answer: temporarily_unavailable is not', async () => {
    await provider.signIn();

    expect(await provider.complete(back('error=temporarily_unavailable'))).toBe('no-answer');
  });

  it.each(noAnswers)('tells a refusal of the provider from a provider that does not answer: %s is not', async (_, answer) => {
    await provider.signIn();
    onToken = answer;

    expect(await afterTheLimit(() => provider.complete(back()), 10_000)).toBe('no-answer');
  });

  it('renews with the refresh token, and opens no frame', async () => {
    await signIn();
    onToken = json(given(2));

    expect(await provider.renew()).toEqual({ accessToken: given(2).access_token, idToken: given(2).id_token });
    await provider.renew();

    expect(sent.map(({ form }) => form)).toEqual(
      [1, 2].map((lap) => ({
        grant_type: 'refresh_token',
        client_id: 'moto-rental-web',
        refresh_token: given(lap).refresh_token,
        scope: 'openid',
      })),
    );
  });

  it('a renewal is refused, or gets no answer: invalid_grant is a refusal', async () => {
    await signIn();
    onToken = json({ error: 'invalid_grant' }, 400);

    expect(await provider.renew()).toBe('refused');
  });

  it.each(noAnswers)('a renewal is refused, or gets no answer: %s is no answer', async (_, answer) => {
    await signIn();
    onToken = answer;

    expect(await afterTheLimit(() => provider.renew(), 10_000)).toBe('no-answer');
  });

  it('a renewal that arrives after the limit is dropped, and the next one asks with the same refresh token', async () => {
    await signIn();
    let arrive: (response: Response) => void = () => undefined;
    onToken = () => new Promise((resolve) => (arrive = resolve));
    expect(await afterTheLimit(() => provider.renew(), 10_000)).toBe('no-answer');
    vi.useRealTimers();

    arrive(await json(given(2))());
    await new Promise((resolve) => setTimeout(resolve, 20));
    onToken = json(given(3));
    await provider.renew();

    expect(sent.at(-1)?.form['refresh_token']).toBe(given(1).refresh_token);
  });

  it('with no refresh token a renewal is refused, nothing is sent and no frame is opened', async () => {
    await signIn(given(1, false));

    expect(await provider.renew()).toBe('refused');
    expect(sent).toEqual([]);
  });

  it('forgets the refresh token when told that the session is over: a renewal sends nothing', async () => {
    await signIn();

    provider.forget();

    expect(await provider.renew()).toBe('refused');
    expect(sent).toEqual([]);
  });

  it('signs out at the provider with the ID token as the hint and the address to come back to', async () => {
    await signIn();

    expect(await provider.signOut()).toBe(true);

    expect(trips).toHaveLength(2);
    expect(trips[1].origin + trips[1].pathname).toBe(document.end_session_endpoint);
    expect(Object.fromEntries(trips[1].searchParams)).toEqual({
      id_token_hint: given(1).id_token,
      post_logout_redirect_uri: 'http://page.test/signed-out',
    });
    expect(await provider.renew()).toBe('refused');
  });

  it('does not leave the page to sign out when the provider does not answer, and forgets the person all the same', async () => {
    await signIn();
    onDocument = networkError;

    expect(await provider.signOut()).toBe(false);

    expect(trips).toHaveLength(1);
    expect(await provider.renew()).toBe('refused');
    expect(sent).toEqual([]);
  });

  it('a renewal that arrives after the sign-out does not bring the person back', async () => {
    await signIn();
    let arrive: (response: Response) => void = () => undefined;
    onToken = () => new Promise((resolve) => (arrive = resolve));
    const renewal = provider.renew();
    await vi.waitFor(() => expect(sent).toHaveLength(1));
    await provider.signOut();
    arrive(await json(given(2))());
    await renewal;

    expect(await provider.renew()).toBe('refused');
    expect(sent).toHaveLength(1);
  });

  it('keeps no token in localStorage or sessionStorage, at any step', async () => {
    const set = vi.spyOn(Storage.prototype, 'setItem');

    await signIn();
    onToken = json(given(2));
    await provider.renew();
    await provider.signOut();
    const written = JSON.stringify(set.mock.calls);
    set.mockRestore();

    expect(written).toContain('code_verifier');
    for (const { access_token, id_token, refresh_token } of [given(1), given(2)]) {
      expect(written).not.toContain(access_token);
      expect(written).not.toContain(id_token);
      expect(written).not.toContain(refresh_token);
    }
  });
});
