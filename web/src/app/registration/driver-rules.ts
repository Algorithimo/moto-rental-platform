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
export function check({ name, cnpj, birthDate, cnhNumber, cnhType }: Typed, today: Date): Partial<Typed> {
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
    birthDate: !birthDate
      ? 'Birth date is required'
      : later(birthDate, yearsBefore(today, 18))
        ? 'Driver must be at least 18 years old'
        : later(yearsBefore(today, 100), birthDate)
          ? 'Birth date cannot be more than 100 years ago'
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

/** The same day of the calendar that many years before, as "yyyy-MM-dd"; of a 29 February, the 28th when there is none. */
function yearsBefore(day: Date, years: number): string {
  const year = day.getFullYear() - years;
  const month = day.getMonth();
  const date = Math.min(day.getDate(), new Date(year, month + 1, 0).getDate());
  return [year, month + 1, date].map((part) => String(part).padStart(2, '0')).join('-');
}

/** Days as text; a year of more than four digits, which a date field takes, is still the later one. */
function later(day: string, other: string): boolean {
  return day.padStart(12, '0') > other.padStart(12, '0');
}
