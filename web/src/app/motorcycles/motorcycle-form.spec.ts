import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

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
});
