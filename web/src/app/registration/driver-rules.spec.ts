import { check, Typed } from './driver-rules';

const GOOD: Typed = { name: 'Driver One', cnpj: '12345678000195', birthDate: '1990-05-15', cnhNumber: '12345678901', cnhType: 'A' };
const TODAY = new Date(2030, 5, 10);

/** What is said about one field, with the others right. */
const said = (field: keyof Typed, value: string, today = TODAY) => check({ ...GOOD, [field]: value }, today)[field];

describe('the rules of the sign-up', () => {
  it('finds nothing in the data of the driver of the cases', () => {
    expect(check(GOOD, TODAY)).toEqual({});
  });

  it('asks for a name of 3 to 200 characters', () => {
    expect(['', '   ', 'ab', 'abc', 'a'.repeat(200), 'a'.repeat(201)].map((name) => said('name', name))).toEqual([
      'Name is required',
      'Name is required',
      'Name must have at least 3 characters',
      undefined,
      undefined,
      'Name must not exceed 200 characters',
    ]);
  });

  it('asks for a company number of 14 digits, whatever the punctuation, and not 14 equal ones', () => {
    const typed = ['', '  ', '1234567800019', '123456780001950', '12.345.678/0001-95', '11.111.111/1111-11', '١٢345678000195'];

    expect(typed.map((cnpj) => said('cnpj', cnpj))).toEqual([
      'CNPJ is required',
      'CNPJ is required',
      'CNPJ must have 14 digits',
      'CNPJ must have 14 digits',
      undefined,
      'CNPJ is not valid',
      'CNPJ must have 14 digits',
    ]);
  });

  it('asks for a licence number of 11 digits and for its category', () => {
    const typed = ['', '  ', '1234567890', '123456789012', '123.456.789-01'];

    expect(typed.map((number) => said('cnhNumber', number))).toEqual([
      'CNH number is required',
      'CNH number is required',
      'CNH must have 11 digits',
      'CNH must have 11 digits',
      undefined,
    ]);
    expect(['', 'A', 'B', 'AB'].map((type) => said('cnhType', type))).toEqual(['CNH type is required: A, B or AB', undefined, undefined, undefined]);
  });

  it('asks for a driver from 18 to 100 years old, by the day', () => {
    // today is 10 June 2030
    const typed = ['', '2012-06-10', '2012-06-11', '1930-06-10', '1930-06-09', '20000-01-01'];

    expect(typed.map((birthDate) => said('birthDate', birthDate))).toEqual([
      'Birth date is required',
      undefined,
      'Driver must be at least 18 years old',
      undefined,
      'Birth date cannot be more than 100 years ago',
      'Driver must be at least 18 years old',
    ]);
  });

  it('counts the years of who was born on 29 February as the API does', () => {
    const born = '2012-02-29';

    expect(said('birthDate', born, new Date(2030, 1, 28))).toBe('Driver must be at least 18 years old');
    expect(said('birthDate', born, new Date(2030, 2, 1))).toBeUndefined();
    // on a 29 February, the day 18 years before is the 28th
    expect(said('birthDate', '2010-02-28', new Date(2028, 1, 29))).toBeUndefined();
    expect(said('birthDate', '2010-03-01', new Date(2028, 1, 29))).toBe('Driver must be at least 18 years old');
  });
});
