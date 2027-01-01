import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { ok } from '../motorcycles/testing';
import { D1, ME, openedAsDriver } from './testing';

const notRegistered = { detail: 'Driver not found' };
const DRIVERS = 'http://api.test/api/drivers';
const TYPED = { name: 'Driver One', cnpj: '12.345.678/0001-95', birthDate: '1990-05-15', cnhNumber: '123.456.789-01', cnhType: 'A' };
const LABELS = { name: 'Full name', cnpj: 'Company number (CNPJ)', birthDate: 'Birth date', cnhNumber: 'Licence number (CNH)', cnhType: 'Licence category' };
const LOST = 'No answer arrived. You may be registered already: open My registration before sending again. My registration';
type Screen = Awaited<ReturnType<typeof openedAsDriver>>;

/** The control of a field, an input or the list of the categories. */
const control = (screen: Screen, field: keyof typeof TYPED) => screen.input(LABELS[field]) as HTMLInputElement;
const fill = (screen: Screen, typed = TYPED) => {
  for (const field of Object.keys(LABELS) as (keyof typeof TYPED)[]) {
    control(screen, field).value = typed[field];
  }
};
/** Fills the form and presses "Sign up". */
const signUp = async (screen: Screen, typed = TYPED) => {
  fill(screen, typed);
  await screen.press('Sign up');
};

const refusedWith = async (screen: Screen, body: object, status: number) => {
  screen.http.expectOne(DRIVERS).flush(body, { status, statusText: 'Refused' });
  await screen.harness.fixture.whenStable();
  screen.harness.detectChanges();
};
const values = (screen: Screen) => (Object.keys(LABELS) as (keyof typeof TYPED)[]).map((field) => control(screen, field).value);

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

  it('UT-030 closes the fields and the button while it signs up, with what was typed', async () => {
    const screen = await openedForm();

    await signUp(screen);

    expect(screen.said('[role="status"] p')).toEqual(['Signing you up']);
    expect(screen.all('input, select').map((element) => (element as HTMLInputElement).disabled)).toEqual([true, true, true, true, true]);
    expect(screen.button('Sign up').disabled).toBe(true);
    const request = screen.http.expectOne(DRIVERS);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(TYPED);
  });

  it('UT-031 tells the five mistakes under their fields, and sends nothing', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date(2030, 5, 10));
    const screen = await openedForm();

    await signUp(screen, { name: '', cnpj: '11.111.111/1111-11', birthDate: '2013-05-15', cnhNumber: '123456', cnhType: '' });
    vi.useRealTimers();
    await screen.harness.fixture.whenStable();

    const fields = (Object.keys(LABELS) as (keyof typeof TYPED)[]).map((field) => control(screen, field));
    const told = fields.map((element) => screen.page().querySelector(`#${element.name}-error`)?.textContent?.trim());
    expect(told).toEqual([
      '! Name is required',
      '! CNPJ is not valid',
      '! Driver must be at least 18 years old',
      '! CNH must have 11 digits',
      '! CNH type is required: A, B or AB',
    ]);
    expect(fields.map((element) => element.getAttribute('aria-invalid'))).toEqual(['true', 'true', 'true', 'true', 'true']);
    expect(control(screen, 'cnhType').getAttribute('aria-describedby')).toBe('cnhType-hint cnhType-error');
    expect(screen.said('[role="alert"] p')).toEqual(['Correct the 5 fields below. Nothing was stored']);
    expect(document.activeElement).toBe(control(screen, 'name'));
    expect(control(screen, 'cnpj').value).toBe('11.111.111/1111-11');
    screen.http.expectNone(DRIVERS);
  });

  it('opens the photo after a 201, and Back does not show the form again', async () => {
    const screen = await openedAsDriver('/registration');
    screen.http.expectOne(ME).flush(notRegistered, { status: 404, statusText: 'Not Found' });
    screen.harness.detectChanges();
    await screen.press('Sign up', 'a');
    screen.http.expectOne(ME).flush(notRegistered, { status: 404, statusText: 'Not Found' });
    screen.harness.detectChanges();
    await signUp(screen);

    screen.http.expectOne(DRIVERS).flush(ok({ ...D1, cnhImageUrl: null, cnhImageReceived: false }), { status: 201, statusText: 'Created' });
    await screen.harness.fixture.whenStable();
    screen.harness.detectChanges();

    expect(TestBed.inject(Router).url).toBe('/registration/photo');
    expect(screen.page().querySelector('h1')?.textContent).toBe('Photo of your licence');
    TestBed.inject(Location).back();
    await screen.harness.fixture.whenStable();
    expect(TestBed.inject(Location).path()).toBe('/registration');
  });

  it('UT-032 says that the company number exists, with the form as typed', async () => {
    const screen = await openedForm();
    await signUp(screen);

    await refusedWith(screen, { detail: 'CNPJ already exists' }, 409);

    expect(screen.said('[role="alert"] p')).toEqual(['CNPJ already exists']);
    expect(screen.said('[role="status"]')).toEqual([]);
    expect(values(screen)).toEqual(Object.values(TYPED));
    expect(control(screen, 'name').disabled).toBe(false);
    expect(screen.button('Sign up').disabled).toBe(false);
  });

  it('UT-033 says that the licence number exists, with the form as typed', async () => {
    const screen = await openedForm();
    await signUp(screen);

    await refusedWith(screen, { detail: 'CNH already exists' }, 409);

    expect(screen.said('[role="alert"] p')).toEqual(['CNH already exists']);
    expect(values(screen)).toEqual(Object.values(TYPED));
  });

  it('shows under their fields what the API refuses and the screen accepted', async () => {
    const screen = await openedForm();
    await signUp(screen, { ...TYPED, cnhType: 'B' });
    const request = screen.http.expectOne(DRIVERS);
    // category B is sent as chosen
    expect(request.request.body.cnhType).toBe('B');

    request.flush({ errors: { birthDate: ['Driver must be at least 18 years old'], cnpj: ['CNPJ is not valid'] } }, { status: 400, statusText: 'Bad Request' });
    await screen.harness.fixture.whenStable();
    screen.harness.detectChanges();

    const told = ['cnpj', 'birthDate'].map((field) => screen.page().querySelector(`#${field}-error`)?.textContent?.trim());
    expect(told).toEqual(['! CNPJ is not valid', '! Driver must be at least 18 years old']);
    expect(screen.said('[role="alert"] p')).toEqual(['Correct the 2 fields below. Nothing was stored']);
    expect(document.activeElement).toBe(control(screen, 'cnpj'));
  });

  it('UT-035 says so too when the API answers the sign-up that the person is registered already', async () => {
    const screen = await openedForm();
    await signUp(screen);

    await refusedWith(screen, { detail: 'You are already registered as a driver' }, 409);

    expect(screen.said('[role="alert"] p')).toEqual(['You are already registered as a driver']);
    expect(screen.link('Open my registration').getAttribute('href')).toBe('/registration');
    expect(screen.all('form')).toEqual([]);
    expect(document.activeElement).toBe(screen.page().querySelector('h1'));
  });

  it('UT-036 says after 30 seconds with no answer that the person may be registered', async () => {
    const screen = await openedForm();
    vi.useFakeTimers();
    fill(screen);
    screen.button('Sign up').click();
    const request = screen.http.expectOne(DRIVERS);

    vi.advanceTimersByTime(30_000);
    screen.harness.detectChanges();
    vi.useRealTimers();

    expect(request.cancelled).toBe(true);
    expect(screen.said('[role="alert"] p')).toEqual([LOST]);
    expect(screen.link('My registration').getAttribute('href')).toBe('/registration');
    expect(values(screen)).toEqual(Object.values(TYPED));
    expect(screen.button('Sign up').disabled).toBe(false);
  });

  it('UT-036 keeps saying that the person may be registered, and not that nothing was stored, when the next press finds a mistake', async () => {
    const screen = await openedForm();
    await signUp(screen);
    screen.http.expectOne(DRIVERS).error(new ProgressEvent('error'));
    await screen.harness.fixture.whenStable();
    screen.harness.detectChanges();

    await signUp(screen, { ...TYPED, name: '' });

    expect(screen.said('[role="alert"] p')).toEqual([LOST]);
    expect(screen.link('My registration').getAttribute('href')).toBe('/registration');
    expect(screen.page().querySelector('#name-error')?.textContent?.trim()).toBe('! Name is required');
    expect(document.activeElement).toBe(control(screen, 'name'));
    screen.http.expectNone(DRIVERS);
  });

  it('UT-036 keeps saying it when the sign-up sent after no answer is refused by the API with a 400', async () => {
    const screen = await openedForm();
    await signUp(screen);
    screen.http.expectOne(DRIVERS).error(new ProgressEvent('error'));
    await screen.harness.fixture.whenStable();
    screen.harness.detectChanges();
    await signUp(screen);

    await refusedWith(screen, { errors: { cnpj: ['CNPJ is not valid'] } }, 400);

    expect(screen.said('[role="alert"] p')).toEqual([LOST]);
    expect(screen.page().querySelector('#cnpj-error')?.textContent?.trim()).toBe('! CNPJ is not valid');
  });

  it('after a 500, says the sentence of the API, keeps what was typed and does not say that nothing was stored (PA-102)', async () => {
    const screen = await openedForm();
    await signUp(screen);

    await refusedWith(screen, { detail: 'An error occurred while processing your request' }, 500);

    expect(screen.said('[role="alert"] p')).toEqual(['An error occurred while processing your request']);
    expect(screen.page().textContent).not.toContain('Nothing was stored');
    expect(values(screen)).toEqual(Object.values(TYPED));
    expect(screen.button('Sign up').disabled).toBe(false);
  });

  it('sends one sign-up for a second press', async () => {
    const screen = await openedForm();
    fill(screen);
    const form = screen.page().querySelector('form')!;

    // both before the button is closed on the screen
    form.requestSubmit();
    form.requestSubmit();

    expect(screen.http.match(DRIVERS).length).toBe(1);
  });

  it('cancels the sign-up when it is left', async () => {
    const screen = await openedForm();
    await signUp(screen);
    const request = screen.http.expectOne(DRIVERS);

    await screen.harness.navigateByUrl('/rentals');

    expect(request.cancelled).toBe(true);
  });
});
