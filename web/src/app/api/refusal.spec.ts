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

  it('says the sentence of an unexpected error when the answer is not of the API', () => {
    const unexpected = { answered: true, sentence: 'An error occurred while processing your request', fields: {} };

    expect(refusalOf(answered(502, '<html><title>Bad gateway</title></html>'))).toEqual(unexpected);
    expect(refusalOf(answered(500, null))).toEqual(unexpected);
  });
});
