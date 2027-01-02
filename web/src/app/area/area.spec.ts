import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { openedAsDriver } from '../registration/testing';

describe('the screen that is not built yet', () => {
  it('says so at the address of the return, and asks the API for nothing', async () => {
    const screen = await openedAsDriver('/rentals/8a820e54-608f-4a22-bf88-d4fa97cdcdfd/return');

    expect(screen.said('h1')).toEqual(['Return this motorcycle']);
    expect(screen.said('main p')).toEqual(['This screen is not built yet']);
    TestBed.inject(HttpTestingController).expectNone(() => true);
  });
});
