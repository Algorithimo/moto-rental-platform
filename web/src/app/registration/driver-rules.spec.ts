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
});
