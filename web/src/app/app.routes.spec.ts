import { TestBed } from '@angular/core/testing';
import { RouterTestingHarness } from '@angular/router/testing';

import { FakeProvider, provideApp } from './auth/testing';

describe('routes', () => {
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: provideApp(new FakeProvider()) });
  });

  const visit = async (url: string) => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    harness.detectChanges();
    return harness.routeNativeElement;
  };

  it('shows the sign-in at the root', async () => {
    const page = await visit('/');

    expect(page?.querySelector('h1')?.textContent).toBe('Rent a motorcycle by the day');
  });

  it('shows the state of the API at /status', async () => {
    const page = await visit('/status');

    expect(page?.querySelector('[role="status"]')?.textContent?.trim()).toBe('Checking the API');
  });

  it('says that an unknown address was not found, with a link to the start', async () => {
    const page = await visit('/any/screen');

    expect(page?.querySelector('h1')?.textContent).toBe('Page not found');
    expect(page?.querySelector('a')?.getAttribute('href')).toBe('/');
  });
});
