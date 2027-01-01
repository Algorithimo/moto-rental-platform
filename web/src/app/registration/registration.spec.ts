import { D1, ME, openedAsDriver } from './testing';

describe('My registration', () => {
  it('UT-046 says "Loading your registration" while the API is asked', async () => {
    const screen = await openedAsDriver('/registration');

    expect(screen.said('[role="status"] p')).toEqual(['Loading your registration']);
    expect(screen.http.expectOne(ME).request.method).toBe('GET');
  });
});
