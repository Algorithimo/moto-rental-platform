import { ME, openedAsDriver } from './testing';

const notRegistered = { detail: 'Driver not found' };

/** The sign-up, opened by a driver who is not registered. */
async function openedForm() {
  const screen = await openedAsDriver('/registration/sign-up');
  screen.http.expectOne(ME).flush(notRegistered, { status: 404, statusText: 'Not Found' });
  screen.harness.detectChanges();
  return screen;
}

describe('the sign-up of a driver', () => {
  it('UT-029 asks for the five things of a driver, and for no identifier', async () => {
    const screen = await openedForm();

    expect(screen.said('label')).toEqual(['Full name', 'Company number (CNPJ)', 'Birth date', 'Licence number (CNH)', 'Licence category']);
    expect(screen.input('Birth date').type).toBe('date');
    expect(screen.input('Company number (CNPJ)').getAttribute('inputmode')).toBe('numeric');
    expect(screen.input('Licence number (CNH)').getAttribute('inputmode')).toBe('numeric');
    expect(screen.said('option')).toEqual(['Choose', 'A', 'B', 'AB']);
    const about = screen.input('Licence category').getAttribute('aria-describedby');
    expect(screen.page().querySelector(`#${about}`)?.textContent).toBe('Only A or AB can rent');
    expect(screen.page().textContent).toContain('Two steps: your data, and then a photo of your licence.');
    expect(screen.button('Sign up').type).toBe('submit');
  });
});
