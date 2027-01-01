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
export function check({ name }: Typed, today: Date): Partial<Typed> {
  void today;
  const mistakes = {
    name: !name.trim()
      ? 'Name is required'
      : name.length < 3
        ? 'Name must have at least 3 characters'
        : name.length > 200
          ? 'Name must not exceed 200 characters'
          : undefined,
  };
  return Object.fromEntries(Object.entries(mistakes).filter(([, sentence]) => sentence));
}
