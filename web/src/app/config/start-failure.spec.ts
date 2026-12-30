import { loadConfig } from './app-config';
import { showStartFailure } from './start-failure';

describe('showStartFailure', () => {
  afterEach(() => {
    document.body.replaceChildren();
    vi.restoreAllMocks();
  });

  it('says that the application could not start', async () => {
    const logged = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    document.body.innerHTML = '<app-root></app-root>';
    const missing = (async () => new Response('', { status: 404 })) as typeof fetch;

    await loadConfig(missing, 1000).catch((error) => showStartFailure(document, error));

    expect(document.querySelector('[role="alert"]')?.textContent).toBe(
      'The application could not start. Reload the page',
    );
    expect(logged).toHaveBeenCalledOnce();
  });
});
