import { HttpErrorResponse } from '@angular/common/http';

import { refusalOf } from './refusal';

const answered = (status: number, error: unknown) => new HttpErrorResponse({ status, error });

describe('refusalOf', () => {
  it('reads the sentence and the fields of a refusal of the API', () => {
    expect(refusalOf(answered(409, { detail: 'Plate already exists' }))).toEqual({
      answered: true,
      sentence: 'Plate already exists',
      fields: {},
    });
    expect(refusalOf(answered(400, { errors: { year: ['Year is required'], plate: ['First', 'Second'] } }))).toEqual({
      answered: true,
      sentence: undefined,
      fields: { year: 'Year is required', plate: 'First' },
    });
  });
});
