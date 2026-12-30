import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { APP_CONFIG } from '../config/app-config';
import { Home } from './home';

describe('Home', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: APP_CONFIG, useValue: { apiUrl: 'http://api.test' } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify({ ignoreCancelled: true }));

  const open = () => {
    const fixture = TestBed.createComponent(Home);
    fixture.detectChanges();
    const page = fixture.nativeElement as HTMLElement;
    return {
      fixture,
      said: () => page.querySelector('[role="status"]')?.textContent?.trim(),
      button: () => page.querySelector('button'),
      request: () => http.expectOne('http://api.test/health'),
    };
  };

  it('says that it is checking until the answer arrives', () => {
    const home = open();

    expect(home.said()).toBe('Checking the API');
    expect(home.button()).toBeNull();
    home.request();
  });

  it('says that the API is available', () => {
    const home = open();

    home.request().flush('Healthy');
    home.fixture.detectChanges();

    expect(home.said()).toBe('The API is available');
    expect(home.button()).toBeNull();
  });

  it('says that the API is unavailable and offers to try again', () => {
    const home = open();

    home.request().error(new ProgressEvent('error'));
    home.fixture.detectChanges();

    expect(home.said()).toBe('The API is unavailable now');
    expect(home.button()?.textContent?.trim()).toBe('Try again');
  });

  it('asks again and shows the new state', () => {
    const home = open();
    home.request().error(new ProgressEvent('error'));
    home.fixture.detectChanges();

    home.button()?.click();
    home.fixture.detectChanges();

    expect(home.said()).toBe('Checking the API');
    expect(home.button()).toBeNull();
    home.request().flush('Healthy');
    home.fixture.detectChanges();
    expect(home.said()).toBe('The API is available');
  });

  it('cancels the request when the page is left', () => {
    const home = open();
    const request = home.request();

    home.fixture.destroy();

    expect(request.cancelled).toBe(true);
  });
});
