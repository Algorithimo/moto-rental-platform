import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { Session } from '../auth/session';
import { FakeProvider } from '../auth/testing';
import { API, openedAt } from './testing';

const TYPED = { identifier: 'MOTO-2024', year: '2024', model: 'Model A', plate: 'PQR2S34' };
type Screen = Awaited<ReturnType<typeof openedAt>>;

const fill = (screen: Screen, typed = TYPED) => {
  for (const [label, value] of [['Identifier', typed.identifier], ['Year', typed.year], ['Model', typed.model], ['Plate', typed.plate]]) {
    screen.input(label).value = value;
  }
};
/** Fills the form and presses "Register". */
const register = async (screen: Screen, typed = TYPED) => {
  fill(screen, typed);
  await screen.press('Register');
};

describe('the registration of a motorcycle', () => {
  it('UT-017 asks for the four things of a motorcycle, and "Cancel" goes back to the list', async () => {
    const screen = await openedAt('/motorcycles');
    await screen.press('Register a motorcycle', 'a');

    expect(TestBed.inject(Router).url).toBe('/motorcycles/new');
    expect(screen.said('label')).toEqual(['Identifier', 'Year', 'Model', 'Plate']);
    expect(screen.input('Year').getAttribute('inputmode')).toBe('numeric');
    const about = screen.input('Plate').getAttribute('aria-describedby');
    expect(screen.page().querySelector(`#${about}`)?.textContent).toBe('ABC1234 or ABC1D23; kept in capitals');
    expect(screen.button('Register').type).toBe('submit');

    await screen.press('Cancel', 'a');
    expect(TestBed.inject(Router).url).toBe('/motorcycles');
  });

  it('UT-018 closes the fields and the button while it registers', async () => {
    const screen = await openedAt('/motorcycles/new');

    await register(screen);

    expect(screen.said('[role="status"]')).toEqual(['Registering']);
    expect(screen.all('input').map((input) => (input as HTMLInputElement).disabled)).toEqual([true, true, true, true]);
    expect(screen.button('Register').disabled).toBe(true);
    expect(screen.all('a').map((link) => link.textContent?.trim())).not.toContain('Cancel');
    const request = screen.http.expectOne(API);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ identifier: 'MOTO-2024', year: 2024, model: 'Model A', plate: 'PQR2S34' });
  });

  it('UT-019 shows the four mistakes under their fields, and sends nothing', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date(2030, 5, 10));
    const screen = await openedAt('/motorcycles/new');

    await register(screen, { identifier: '', year: '2032', model: '', plate: 'PQR-234' });

    const fields = ['Identifier', 'Year', 'Model', 'Plate'].map((label) => screen.input(label));
    const told = fields.map((input) => {
      const ids = input.getAttribute('aria-describedby')?.split(' ') ?? [];
      return ids.map((id) => screen.page().querySelector(`#${id}`)?.textContent?.trim());
    });
    expect(told).toEqual([
      ['! Identifier is required'],
      ['! Year must be between 1900 and 2031'],
      ['! Model is required'],
      ['ABC1234 or ABC1D23; kept in capitals', '! Plate must be in format ABC1234 or ABC1D23'],
    ]);
    expect(fields.map((input) => input.getAttribute('aria-invalid'))).toEqual(['true', 'true', 'true', 'true']);
    expect(screen.said('[role="alert"] p')).toEqual(['Correct the 4 fields below. Nothing was registered']);
    expect(fields.map((input) => input.value)).toEqual(['', '2032', '', 'PQR-234']);
    screen.http.expectNone(API);
    vi.useRealTimers();
  });

  it('UT-020 says that the plate exists, with the form as typed', async () => {
    const screen = await openedAt('/motorcycles/new');
    await register(screen, { ...TYPED, plate: 'ABC1D23' });

    screen.http.expectOne(API).flush({ detail: 'Plate already exists' }, { status: 409, statusText: 'Conflict' });
    screen.harness.detectChanges();

    expect(screen.said('[role="alert"] p')).toEqual(['Plate already exists']);
    expect(screen.said('[role="status"]')).toEqual([]);
    expect(screen.input('Plate').value).toBe('ABC1D23');
    expect(screen.input('Plate').disabled).toBe(false);
    expect(screen.button('Register').disabled).toBe(false);
  });

  it('with the provider down and a token that works, a refusal keeps the person and what was typed (PA-119)', async () => {
    const provider = new FakeProvider();
    const screen = await openedAt('/motorcycles/new', provider);
    provider.answers = false;
    provider.renewal = 'no-answer';
    await register(screen);

    screen.http.expectOne(API).flush({ detail: 'Plate already exists' }, { status: 409, statusText: 'Conflict' });
    screen.harness.detectChanges();

    expect(TestBed.inject(Router).url).toBe('/motorcycles/new');
    expect(TestBed.inject(Session).person()?.name).toBe('Admin One');
    expect(screen.input('Plate').value).toBe('PQR2S34');
  });

  it('UT-021 says that no answer arrived, and leads to the list', async () => {
    const screen = await openedAt('/motorcycles/new');
    const sentence = 'No answer arrived. The motorcycle may have been registered: look for its plate before sending again. Open the list';

    await register(screen);
    screen.http.expectOne(API).error(new ProgressEvent('error'));
    screen.harness.detectChanges();
    expect(screen.said('[role="alert"] p')).toEqual([sentence]);
    expect(screen.button('Register').disabled).toBe(false);
    expect(screen.input('Plate').value).toBe('PQR2S34');

    vi.useFakeTimers();
    screen.button('Register').click();
    screen.harness.detectChanges();
    expect(screen.said('[role="alert"]')).toEqual([]);
    const request = screen.http.expectOne(API);
    vi.advanceTimersByTime(30_000);
    screen.harness.detectChanges();
    vi.useRealTimers();
    expect(request.cancelled).toBe(true);
    expect(screen.said('[role="alert"] p')).toEqual([sentence]);

    await screen.press('Open the list', 'a');
    expect(TestBed.inject(Router).url).toBe('/motorcycles');
  });

  const typedNow = (screen: Screen) => ['Identifier', 'Year', 'Model', 'Plate'].map((label) => screen.input(label).value);
  const answer = (screen: Screen, status: number, body: object) => {
    screen.http.expectOne(API).flush(body, { status, statusText: 'Refused' });
    screen.harness.detectChanges();
  };

  it('a mistake that only the API sees is told under its field', async () => {
    const screen = await openedAt('/motorcycles/new');
    await register(screen);

    answer(screen, 400, { errors: { year: ['Year must be between 1900 and 2000'] } });

    expect(screen.said('.field.wrong .error')).toEqual(['! Year must be between 1900 and 2000']);
    expect(screen.input('Year').getAttribute('aria-invalid')).toBe('true');
    expect(screen.said('[role="alert"] p')).toEqual(['Correct the field below. Nothing was registered']);
    expect(typedNow(screen)).toEqual(Object.values(TYPED));
  });

  it('an unexpected error shows the sentence of the API and keeps what was typed (PA-102)', async () => {
    const screen = await openedAt('/motorcycles/new');
    await register(screen);

    answer(screen, 500, { detail: 'An error occurred while processing your request' });

    expect(screen.said('[role="alert"] p')).toEqual(['An error occurred while processing your request']);
    expect(screen.page().textContent).not.toContain('Nothing was registered');
    expect(typedNow(screen)).toEqual(Object.values(TYPED));
    expect(screen.all('input, button').some((element) => (element as HTMLInputElement).disabled)).toBe(false);

    await screen.press('Register');
    answer(screen, 409, { detail: 'Plate already exists' });
    expect(screen.said('[role="alert"] p')).toEqual(['Plate already exists']);
  });

  it('too many requests are told with the sentence of the API, and what was typed stays', async () => {
    const screen = await openedAt('/motorcycles/new');
    await register(screen);

    answer(screen, 429, { detail: 'Too many requests. Try again in 20 seconds' });

    expect(screen.said('[role="alert"] p')).toEqual(['Too many requests. Try again in 20 seconds']);
    expect(typedNow(screen)).toEqual(Object.values(TYPED));
  });

  it('a registration sent again after its answer was lost says that the plate exists', async () => {
    const screen = await openedAt('/motorcycles/new');
    await register(screen);
    screen.http.expectOne(API).error(new ProgressEvent('error'));
    screen.harness.detectChanges();

    await screen.press('Register');
    answer(screen, 409, { detail: 'Plate already exists' });

    expect(screen.said('[role="alert"] p')).toEqual(['Plate already exists']);
  });

  it('who leaves while it registers stays where they went', async () => {
    const screen = await openedAt('/motorcycles/new');
    await register(screen);
    const request = screen.http.expectOne(API);

    await screen.press('Notifications', 'a');

    // the answer comes to nobody: the request was given up with the form
    expect(request.cancelled).toBe(true);
    expect(TestBed.inject(Router).url).toBe('/notifications');
  });

  it('one press sends one registration, also with a second one before the screen changes', async () => {
    const screen = await openedAt('/motorcycles/new');
    fill(screen);

    screen.button('Register').click();
    screen.button('Register').click();
    screen.harness.detectChanges();
    // Enter in a field, while it runs
    screen.page().querySelector('form')!.dispatchEvent(new Event('submit'));
    screen.harness.detectChanges();

    expect(screen.said('[role="status"]')).toEqual(['Registering']);
    expect(screen.said('[role="alert"]')).toEqual([]);
    screen.http.expectOne(API);
  });

  it.each([
    [409, { detail: 'Plate already exists' }, 'the title'],
    [400, { errors: { plate: ['Plate is required'], model: ['Model is required'] } }, 'Model'],
  ])('after a refusal (%i), the keyboard is where the correction is', async (status, body, where) => {
    const screen = await openedAt('/motorcycles/new');
    await register(screen);

    answer(screen, status, body);
    await screen.harness.fixture.whenStable();

    const expected = where === 'the title' ? screen.page().querySelector('h1') : screen.input(where);
    expect(document.activeElement).toBe(expected);
  });

  it('a 401 or a 403 shows no error of the form: the page of each takes its place', async () => {
    for (const [status, address, sentence] of [
      [403, '/signin/forbidden', 'Your account may not open this page'],
      [401, '/signin/ended', 'Your session ended. Sign in again'],
    ] as const) {
      TestBed.resetTestingModule();
      const screen = await openedAt('/motorcycles/new');
      await register(screen);

      // the provider of the test refuses the renewal of the token
      answer(screen, status, {});
      await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe(address));
      screen.harness.detectChanges();

      expect(screen.said('[role="alert"], [role="alert"] p')).toEqual([sentence]);
      expect(screen.all('form')).toEqual([]);
    }
  });
});
