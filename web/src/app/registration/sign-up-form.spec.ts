import { ok } from '../motorcycles/testing';
import { D1, ME, openedAsDriver } from './testing';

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

  it('UT-035 says on opening that the person is registered already, with no form', async () => {
    const screen = await openedAsDriver('/registration/sign-up');

    screen.http.expectOne(ME).flush(ok(D1));
    screen.harness.detectChanges();

    expect(screen.said('[role="alert"] p')).toEqual(['You are already registered as a driver']);
    expect(screen.link('Open my registration').getAttribute('href')).toBe('/registration');
    expect(screen.all('form')).toEqual([]);
  });

  it('shows no form while it does not know who is registered, and "Try again" reads again', async () => {
    const screen = await openedAsDriver('/registration/sign-up');
    expect(screen.said('[role="status"] p')).toEqual(['Loading your registration']);

    screen.http.expectOne(ME).flush({ detail: 'An error occurred while processing your request' }, { status: 500, statusText: 'Internal Server Error' });
    screen.harness.detectChanges();
    expect(screen.said('[role="alert"] p')).toEqual(['An error occurred while processing your request']);
    expect(screen.all('form')).toEqual([]);

    await screen.press('Try again');
    expect(screen.said('[role="status"] p')).toEqual(['Loading your registration']);
    screen.http.expectOne(ME).flush(notRegistered, { status: 404, statusText: 'Not Found' });
    screen.harness.detectChanges();
    expect(screen.all('form').length).toBe(1);
    expect(screen.said('[role="alert"]')).toEqual([]);
  });
});
