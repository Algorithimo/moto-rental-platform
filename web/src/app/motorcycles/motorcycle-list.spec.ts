import { API, openedAt } from './testing';

describe('the fleet', () => {
  it('UT-009 says that the motorcycles are being loaded', async () => {
    const screen = await openedAt('/motorcycles');

    expect(screen.said('[role="status"]')).toEqual(['Loading the motorcycles']);
    screen.http.expectOne(`${API}?page=1`);
  });
});
