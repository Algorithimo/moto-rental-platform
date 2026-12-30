import { loadConfig } from './app-config';

const answer = (body: unknown, status = 200) =>
  (async () => new Response(typeof body === 'string' ? body : JSON.stringify(body), { status })) as typeof fetch;

const issuer = 'http://localhost:8180/realms/moto-rental';

describe('loadConfig', () => {
  it('reads the address of the API and the address of the provider from config.json', async () => {
    const fetchFn = vi.fn(answer({ apiUrl: 'http://localhost:8080', issuer }));
    await expect(loadConfig(fetchFn, 1000)).resolves.toEqual({ apiUrl: 'http://localhost:8080', issuer });
    expect(fetchFn).toHaveBeenCalledWith('/config.json', expect.anything());
  });

  it('removes the slash at the end of each address', async () => {
    await expect(loadConfig(answer({ apiUrl: 'http://localhost:8080/', issuer: `${issuer}/` }), 1000)).resolves.toEqual({
      apiUrl: 'http://localhost:8080',
      issuer,
    });
  });

  it.each([
    ['no address', { issuer }],
    ['an empty address', { apiUrl: '', issuer }],
    ['a path', { apiUrl: '/api', issuer }],
    ['another protocol', { apiUrl: 'ftp://x', issuer }],
    ['a page and not JSON', '<!doctype html><title>A page</title>'],
  ])('refuses a configuration with no usable address: %s', async (_, body) => {
    await expect(loadConfig(answer(body), 1000)).rejects.toThrow();
  });

  it.each([
    ['absent', undefined],
    ['empty', ''],
    ['a path', '/realms/moto-rental'],
    ['another protocol', 'ftp://x'],
  ])('refuses a configuration with no usable provider: %s', async (_, address) => {
    await expect(loadConfig(answer({ apiUrl: 'http://localhost:8080', issuer: address }), 1000)).rejects.toThrow('issuer');
  });

  it('refuses an answer that is not 200', async () => {
    await expect(loadConfig(answer({ apiUrl: 'http://localhost:8080', issuer }, 404), 1000)).rejects.toThrow();
  });

  it('gives up on config.json when it does not answer in time', async () => {
    // ends only when it is cancelled
    const silent = ((_, init) =>
      new Promise((_, reject) => init?.signal?.addEventListener('abort', () => reject(init.signal?.reason)))) as typeof fetch;

    await expect(loadConfig(silent, 10)).rejects.toThrow(/time/i);
  }, 1000);
});
