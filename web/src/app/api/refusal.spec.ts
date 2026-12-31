import { HttpErrorResponse } from '@angular/common/http';
import { TimeoutError } from 'rxjs';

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

  it('tells an answer that never arrived', () => {
    const none = { answered: false };

    expect(refusalOf(answered(0, new ProgressEvent('error')))).toEqual(none);
    expect(refusalOf(new TimeoutError())).toEqual(none);
    // a 201 whose body is not JSON: the client has no answer to show
    expect(refusalOf(answered(201, { error: new SyntaxError('Unexpected token'), text: '<html>' }))).toEqual(none);
  });
});
