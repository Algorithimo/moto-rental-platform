import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { API, openedAt } from './testing';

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
});
