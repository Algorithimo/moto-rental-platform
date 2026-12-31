import { check, Typed } from './motorcycle-rules';

const DAY = new Date(2030, 5, 10);
const RIGHT: Typed = { identifier: 'MOTO-2024', year: '2024', model: 'Model A', plate: 'PQR2S34' };
const YEARS = 'Year must be between 1900 and 2031';
const FORMAT = 'Plate must be in format ABC1234 or ABC1D23';

/** The sentence for this value in this field, with the other three right. */
const said = (field: keyof Typed, value: string, today = DAY) => check({ ...RIGHT, [field]: value }, today)[field];

describe('rules of a motorcycle', () => {
  it.each<[keyof Typed, string, string | undefined]>([
    ['identifier', '', 'Identifier is required'],
    ['identifier', '   ', 'Identifier is required'],
    ['identifier', 'a'.repeat(50), undefined],
    ['identifier', 'MOTO-001', undefined],
    ['identifier', 'a'.repeat(51), 'Identifier must not exceed 50 characters'],
    ['year', '', 'Year is required'],
    ['year', '  ', 'Year is required'],
    ['year', '1900', undefined],
    ['year', '2031', undefined],
    ['year', ' 2024 ', undefined],
    ['year', '20a4', 'Must be a whole number'],
    ['year', '2024.5', 'Must be a whole number'],
    ['year', '1899', YEARS],
    ['year', '2032', YEARS],
    ['model', '', 'Model is required'],
    ['model', ' ', 'Model is required'],
    ['model', 'm'.repeat(100), undefined],
    ['model', 'm'.repeat(101), 'Model must not exceed 100 characters'],
    ['plate', '', 'Plate is required'],
    ['plate', '  ', 'Plate is required'],
    ['plate', 'ABC1234', undefined],
    ['plate', 'ABC1D23', undefined],
    ['plate', 'abc1d23', undefined],
    ['plate', ' abc1d23 ', undefined],
    ['plate', 'PQR-234', FORMAT],
    ['plate', 'ABC12345', FORMAT],
    ['plate', 'AB11234', FORMAT],
  ])('of the %s "%s" says %s', (field, value, sentence) => {
    expect(said(field, value)).toBe(sentence);
  });

  it('accepts next year, whichever the day', () => {
    expect(said('year', '2032', new Date(2031, 0, 1))).toBeUndefined();
    expect(said('year', '2033', new Date(2031, 0, 1))).toBe('Year must be between 1900 and 2032');
  });
});
