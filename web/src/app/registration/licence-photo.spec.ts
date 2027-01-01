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
});
