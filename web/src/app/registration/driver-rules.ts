/** The five fields as they are typed; the birth date is "yyyy-MM-dd", what a date field gives. */
export interface Typed {
  name: string;
  cnpj: string;
  birthDate: string;
  cnhNumber: string;
  cnhType: string;
}

/**
 * The first mistake of each field, with the sentences of the API: a copy of `CreateDriverRequestValidator`, so the five are
 * told at once and nothing is sent. The API has the last word, and "today" is the one of the browser.
 */
export function check({ name, cnpj, cnhNumber, cnhType }: Typed, today: Date): Partial<Typed> {
  void today;
  const mistakes = {
    name: !name.trim()
      ? 'Name is required'
      : name.length < 3
        ? 'Name must have at least 3 characters'
        : name.length > 200
          ? 'Name must not exceed 200 characters'
          : undefined,
    cnpj: !cnpj.trim()
      ? 'CNPJ is required'
      : digits(cnpj).length !== 14
        ? 'CNPJ must have 14 digits'
        : /^(.)\1*$/.test(digits(cnpj))
          ? 'CNPJ is not valid'
          : undefined,
    cnhNumber: !cnhNumber.trim() ? 'CNH number is required' : digits(cnhNumber).length !== 11 ? 'CNH must have 11 digits' : undefined,
    cnhType: cnhType ? undefined : 'CNH type is required: A, B or AB',
  };
  return Object.fromEntries(Object.entries(mistakes).filter(([, sentence]) => sentence));
}

/** Only 0 to 9 are kept, as the API does (`DocumentDigits`). */
function digits(typed: string): string {
  return typed.replace(/[^0-9]/g, '');
}
