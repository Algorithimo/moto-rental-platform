import { HttpEventType } from '@angular/common/http';
import { TestRequest } from '@angular/common/http/testing';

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

const PHOTO = `http://api.test/api/drivers/${D1.id}/cnh-image`;

/** Answers the request, and waits for what follows. */
async function refused(screen: Screen, request: TestRequest, body: object, status: number) {
  request.flush(body, { status, statusText: 'Refused' });
  await screen.harness.fixture.whenStable();
  screen.harness.detectChanges();
}
/** What is on the screen about a refusal of the file: its sentence, the file and the buttons. */
const refusalShown = (screen: Screen) => [screen.said('[role="alert"] p'), screen.said('.file strong'), screen.said('button')];

/** Presses the button that sends, answers the read that goes before, and gives the request of the photo. */
async function sent(screen: Screen, button = 'Send') {
  await screen.press(button);
  screen.http.expectOne(ME).flush(ok(NO_PHOTO));
  return screen.http.expectOne(PHOTO);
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

  it('UT-039 says that it is sending, with the part already sent, and closes the button', async () => {
    const screen = await openedPhoto();
    const file = fileOf('licence.png');
    await pick(screen, file);
    const progress = () => screen.page().querySelector<HTMLProgressElement>('progress')!;

    await screen.press('Send');
    expect(screen.said('[role="status"] p')).toEqual(['Sending the photo']);
    expect(screen.button('Send').disabled).toBe(true);
    expect(screen.said('button')).toEqual(['Sign out', 'Send']);
    screen.http.expectOne(ME).flush(ok(NO_PHOTO));
    const request = screen.http.expectOne(PHOTO);
    request.event({ type: HttpEventType.UploadProgress, loaded: file.size / 4 });
    screen.harness.detectChanges();

    expect([progress().value, progress().max, progress().getAttribute('aria-label')]).toEqual([25, 100, 'Part of the photo already sent']);
    expect(screen.page().textContent).toContain('25%');
    expect(screen.said('.file strong')).toEqual(['licence.png']);
    expect((request.request.body as FormData).get('file')).toEqual(file);
    // the prototype, "photo-loading": no hint with the file on its way
    expect(screen.said('.hint')).toEqual([]);
  });

  it('UT-040 says that the photo was received and that the person can rent', async () => {
    const screen = await openedPhoto();
    await pick(screen, fileOf('licence.png'));

    (await sent(screen)).flush(ok(D1));
    await screen.harness.fixture.whenStable();
    screen.harness.detectChanges();

    expect(screen.said('[role="status"] p')).toEqual(['Photo received']);
    expect(screen.page().textContent).toContain('You can rent now.');
    expect(screen.link('Choose a motorcycle').getAttribute('href')).toBe('/rent');
    expect(screen.link('See my registration').getAttribute('href')).toBe('/registration');
    expect(screen.all('.file, progress, input, .drop')).toEqual([]);
    expect(document.activeElement).toBe(screen.page().querySelector('h1'));
  });

  it('says to category B that only A or AB can rent, after the photo, and offers no motorcycle', async () => {
    const screen = await openedPhoto({ ...NO_PHOTO, cnhType: 'B' });
    await pick(screen, fileOf('licence.png'));

    (await sent(screen)).flush(ok({ ...D1, cnhType: 'B' }));
    await screen.harness.fixture.whenStable();
    screen.harness.detectChanges();

    expect(screen.page().textContent).toContain('Only A or AB can rent');
    expect(screen.page().textContent).not.toContain('You can rent now');
    expect(screen.said('a')).not.toContain('Choose a motorcycle');
    expect(screen.said('a')).toContain('See my registration');
  });

  it('UT-042 shows "File is required" of the API, and offers another file', async () => {
    const screen = await openedPhoto();
    await pick(screen, fileOf('licence.png'));

    await refused(screen, await sent(screen), { errors: { file: ['File is required'] } }, 400);

    expect(refusalShown(screen)).toEqual([['File is required'], ['licence.png'], ['Sign out', 'Choose another']]);
    expect(screen.said('[role="status"]')).toEqual([]);
    expect(screen.all('progress')).toEqual([]);
    expect(document.activeElement).toBe(screen.page().querySelector('h1'));
  });

  it('shows the refusal of the API of a content that is not of the name, and of a file too large', async () => {
    const screen = await openedPhoto();
    await pick(screen, fileOf('cnh.png'));
    await refused(screen, await sent(screen), { errors: { file: ['Invalid image format. Only PNG, BMP and JPEG are allowed'] } }, 400);
    expect(refusalShown(screen)).toEqual([['Invalid image format. Only PNG, BMP and JPEG are allowed'], ['cnh.png'], ['Sign out', 'Choose another']]);

    await pick(screen, fileOf('other.png'));
    expect(screen.said('[role="alert"]')).toEqual([]);
    await refused(screen, await sent(screen), { detail: 'The photo is larger than 5 MB' }, 413);
    expect(refusalShown(screen)).toEqual([['The photo is larger than 5 MB'], ['other.png'], ['Sign out', 'Choose another']]);
  });

  it('UT-045 says after 30 seconds with no answer to send again, with the same file', async () => {
    const screen = await openedPhoto();
    const file = fileOf('licence.png');
    await pick(screen, file);
    vi.useFakeTimers();
    screen.button('Send').click();
    screen.http.expectOne(ME).flush(ok(NO_PHOTO));
    const request = screen.http.expectOne(PHOTO);

    vi.advanceTimersByTime(30_000);
    screen.harness.detectChanges();
    vi.useRealTimers();

    expect(request.cancelled).toBe(true);
    expect(refusalShown(screen)).toEqual([
      ['No answer arrived. Send the photo again: it takes the place of the one before'],
      ['licence.png'],
      ['Sign out', 'Send again'],
    ]);
    // the prototype, "photo-error": no hint under a file that was sent
    expect(screen.said('.hint')).toEqual([]);
    const again = await sent(screen, 'Send again');
    expect((again.request.body as FormData).get('file')).toEqual(file);
    expect(screen.said('[role="alert"]')).toEqual([]);
  });

  it('after a 500, says the sentence of the API and sends the same file again (PA-102)', async () => {
    const screen = await openedPhoto();
    const file = fileOf('licence.png');
    await pick(screen, file);

    await refused(screen, await sent(screen), { detail: 'An error occurred while processing your request' }, 500);

    expect(refusalShown(screen)).toEqual([['An error occurred while processing your request'], ['licence.png'], ['Sign out', 'Send again']]);
    const again = await sent(screen, 'Send again');
    expect((again.request.body as FormData).get('file')).toEqual(file);
    again.flush(ok(D1));
    await screen.harness.fixture.whenStable();
    screen.harness.detectChanges();
    expect(screen.said('[role="status"] p')).toEqual(['Photo received']);
  });

  it('keeps the file when the driver was changed by another request, or the read before the photo fails', async () => {
    const screen = await openedPhoto();
    await pick(screen, fileOf('licence.png'));
    const conflict = 'The driver was changed or deleted by another request. Read it again and repeat the operation';

    await refused(screen, await sent(screen), { detail: conflict }, 409);
    expect(refusalShown(screen)).toEqual([[conflict], ['licence.png'], ['Sign out', 'Send again']]);

    await screen.press('Send again');
    await refused(screen, screen.http.expectOne(ME), { detail: 'Driver not found' }, 404);
    expect(refusalShown(screen)).toEqual([['Driver not found'], ['licence.png'], ['Sign out', 'Send again']]);
    screen.http.expectNone(PHOTO);
  });

  it('sends one photo for a second press', async () => {
    const screen = await openedPhoto();
    await pick(screen, fileOf('licence.png'));
    const button = screen.button('Send');

    // both before the button is closed on the screen
    button.click();
    button.click();

    expect(screen.http.match(ME).length).toBe(1);
  });

  it('cancels the photo when it is left', async () => {
    const screen = await openedPhoto();
    await pick(screen, fileOf('licence.png'));
    const request = await sent(screen);

    await screen.harness.navigateByUrl('/rentals');

    expect(request.cancelled).toBe(true);
  });
});
