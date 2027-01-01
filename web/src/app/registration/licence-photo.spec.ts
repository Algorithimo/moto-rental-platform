import { ok } from '../motorcycles/testing';
import { D1, ME, NO_PHOTO, openedAsDriver } from './testing';

const HINT = 'PNG, BMP or JPEG, up to 5 MB';

/** The photo, opened by this driver. */
async function openedPhoto(driver = NO_PHOTO) {
  const screen = await openedAsDriver('/registration/photo');
  screen.http.expectOne(ME).flush(ok(driver));
  screen.harness.detectChanges();
  return screen;
}

describe('the photo of the licence', () => {
  it('UT-037 asks who has no photo to choose one, and says which', async () => {
    const screen = await openedPhoto();

    expect(screen.said('[role="status"] p')).toEqual(['You are registered. Send the photo of your licence: without it you cannot rent']);
    expect(screen.button('Choose the photo').type).toBe('button');
    expect(screen.said('.drop .hint')).toEqual([HINT]);
    const picker = screen.page().querySelector<HTMLInputElement>('input[type="file"]')!;
    expect([picker.accept, picker.hidden]).toEqual(['.png,.bmp,.jpg,.jpeg', true]);
  });

  it('UT-041 says that a new photo takes the place of the one there is, and shows none', async () => {
    const screen = await openedPhoto(D1);

    expect(screen.page().textContent).toContain('We have a photo. A new one takes its place');
    expect(screen.page().textContent).not.toContain('You are registered');
    expect(screen.button('Choose the photo')).toBeTruthy();
    expect(screen.all('img')).toEqual([]);
  });

  it('shows no box for the photo while it does not know who is registered, and "Try again" reads again', async () => {
    const screen = await openedAsDriver('/registration/photo');
    expect(screen.said('[role="status"] p')).toEqual(['Loading your registration']);

    screen.http.expectOne(ME).flush({ detail: 'An error occurred while processing your request' }, { status: 500, statusText: 'Internal Server Error' });
    screen.harness.detectChanges();
    expect(screen.said('[role="alert"] p')).toEqual(['An error occurred while processing your request']);
    expect(screen.all('.drop, input')).toEqual([]);

    await screen.press('Try again');
    screen.http.expectOne(ME).flush(ok(NO_PHOTO));
    screen.harness.detectChanges();
    expect(screen.all('.drop').length).toBe(1);
    expect(screen.said('[role="alert"]')).toEqual([]);
  });

  it('says to who is not registered that they are not, and leads to the sign-up', async () => {
    const screen = await openedAsDriver('/registration/photo');

    screen.http.expectOne(ME).flush({ detail: 'Driver not found' }, { status: 404, statusText: 'Not Found' });
    screen.harness.detectChanges();

    expect(screen.said('.nothing p')).toEqual(['You are not registered as a driver yet']);
    expect(screen.link('Sign up').getAttribute('href')).toBe('/registration/sign-up');
    expect(screen.all('.drop, input, [role="alert"]')).toEqual([]);
  });
});
