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
});
