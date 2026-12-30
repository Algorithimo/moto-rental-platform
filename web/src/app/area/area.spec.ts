import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';
import { RouterTestingHarness } from '@angular/router/testing';

import { Session } from '../auth/session';
import { FakeProvider, provideApp } from '../auth/testing';

describe('Area', () => {
  const read = 'http://api.test/api/admin/notifications?pageSize=1';
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: provideApp(new FakeProvider()) });
    http = TestBed.inject(HttpTestingController);
    await TestBed.inject(Session).complete('/signin/callback');
    harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/notifications');
    harness.detectChanges();
  });

  const page = () => harness.fixture.nativeElement as HTMLElement;
  const said = () => page().querySelector('[role="status"]')?.textContent?.trim();
  const again = () => [...page().querySelectorAll('button')].find((button) => button.textContent?.trim() === 'Ask the API again');

  it('an area asks the API when it opens and when asked again, and says what it was answered', () => {
    expect(page().querySelector('h1')?.textContent).toBe('Notifications');
    expect(page().textContent).toContain('This screen is not built yet');
    expect(said()).toBe('Asking the API');
    http.expectOne(read).flush({ items: [] });
    harness.detectChanges();
    expect(said()).toBe('The API answered 200');

    again()?.click();
    harness.detectChanges();
    expect(said()).toBe('Asking the API');
    http.expectOne(read).flush(null, { status: 500, statusText: 'Other' });
    harness.detectChanges();
    expect(said()).toBe('The API answered 500');

    again()?.click();
    http.expectOne(read).error(new ProgressEvent('error'));
    harness.detectChanges();
    expect(said()).toBe('The API did not answer');
  });

  it('cancels its request when it is left', async () => {
    const request = http.expectOne(read);

    await harness.navigateByUrl('/motorcycles');

    expect(request.cancelled).toBe(true);
  });
});
