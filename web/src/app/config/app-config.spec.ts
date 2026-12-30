import { loadConfig } from './app-config';

const answer = (body: unknown, status = 200) =>
  (async () => new Response(typeof body === 'string' ? body : JSON.stringify(body), { status })) as typeof fetch;

describe('loadConfig', () => {
  it('reads the address of the API from config.json', async () => {
    const fetchFn = vi.fn(answer({ apiUrl: 'http://localhost:8080' }));
    await expect(loadConfig(fetchFn, 1000)).resolves.toEqual({ apiUrl: 'http://localhost:8080' });
    expect(fetchFn).toHaveBeenCalledWith('/config.json', expect.anything());
  });
});
