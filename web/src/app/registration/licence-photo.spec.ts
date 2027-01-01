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

type Screen = Awaited<ReturnType<typeof openedPhoto>>;
const fileOf = (name: string, size = 1_258_291) => new File([new Uint8Array(size)], name);
const picker = (screen: Screen) => screen.page().querySelector<HTMLInputElement>('input[type="file"]')!;

/** Picks the file in the window that the browser opens. */
async function pick(screen: Screen, file: File) {
  // jsdom has no DataTransfer, by which a test would fill the input
  Object.defineProperty(picker(screen), 'files', { value: [file], configurable: true });
  picker(screen).dispatchEvent(new Event('change'));
  await screen.harness.fixture.whenStable();
  screen.harness.detectChanges();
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

  it('UT-038 shows the name and the size of what was chosen, and sends nothing yet', async () => {
    const screen = await openedPhoto();
    const opened = vi.spyOn(picker(screen), 'click');

    await screen.press('Choose the photo');
    expect(opened).toHaveBeenCalledOnce();
    await pick(screen, fileOf('licence.png'));

    expect([...screen.said('.file strong'), ...screen.said('.file span')]).toEqual(['licence.png', '1.2 MB']);
    expect(screen.said('.hint')).toEqual([HINT]);
    expect(screen.said('button')).toEqual(['Sign out', 'Send', 'Choose another']);
    expect(document.activeElement).toBe(screen.button('Send'));
    screen.http.expectNone(() => true);
  });

  it('UT-043 refuses another type when it is chosen, with the sentence of the API, and sends nothing', async () => {
    const screen = await openedPhoto();

    for (const name of ['cnh.gif', 'cnh', 'cnh.png.pdf', 'png']) {
      await pick(screen, fileOf(name));

      expect(screen.said('[role="alert"] p')).toEqual(['Invalid image format. Only PNG, BMP and JPEG are allowed']);
      expect(screen.said('.file strong')).toEqual([name]);
      expect(screen.said('button')).toEqual(['Sign out', 'Choose another']);
    }
    screen.http.expectNone(() => true);
  });

  it('accepts each type of photo, whatever the case of its ending', async () => {
    const screen = await openedPhoto();

    for (const name of ['CNH.JPEG', 'cnh.Jpg', 'cnh.BMP', 'cnh.png']) {
      await pick(screen, fileOf(name));

      expect(screen.said('[role="alert"]')).toEqual([]);
      expect(screen.button('Send')).toBeTruthy();
    }
  });

  it('UT-044 refuses a file of one byte over 5 MB when it is chosen, and accepts exactly 5 MB', async () => {
    const screen = await openedPhoto();

    await pick(screen, fileOf('cnh.png', 5 * 1024 * 1024 + 1));
    expect(screen.said('[role="alert"] p')).toEqual(['The photo is larger than 5 MB']);
    expect(screen.said('button')).toEqual(['Sign out', 'Choose another']);

    await pick(screen, fileOf('cnh.png', 5 * 1024 * 1024));
    expect(screen.said('[role="alert"]')).toEqual([]);
    expect(screen.button('Send')).toBeTruthy();
    screen.http.expectNone(() => true);
  });

  it('empties the window after each choice, so the same file can be chosen again', async () => {
    const screen = await openedPhoto();
    const written: string[] = [];
    Object.defineProperty(picker(screen), 'value', { set: (value: string) => written.push(value), configurable: true });

    await pick(screen, fileOf('licence.png'));
    await pick(screen, fileOf('licence.png'));

    expect(written).toEqual(['', '']);
    expect(screen.said('.file strong')).toEqual(['licence.png']);
  });
});
