import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { routes } from './app.routes';
import { APP_CONFIG } from './config/app-config';

describe('routes', () => {
  const visit = async (url: string) => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: APP_CONFIG, useValue: { apiUrl: 'http://api.test' } },
      ],
    });
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    harness.detectChanges();
    return harness.routeNativeElement;
  };

  it('shows the home page at the root', async () => {
    const page = await visit('/');

    expect(page?.querySelector('[role="status"]')?.textContent?.trim()).toBe('Checking the API');
  });

  it('says that an unknown address was not found, with a link to the home page', async () => {
    const page = await visit('/any/screen');

    expect(page?.querySelector('h1')?.textContent).toBe('Page not found');
    expect(page?.querySelector('a')?.getAttribute('href')).toBe('/');
  });
});
