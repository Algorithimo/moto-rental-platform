/** The four fields as they are typed. */
export interface Typed {
  identifier: string;
  year: string;
  model: string;
  plate: string;
}

/**
 * The first mistake of each field, with the sentences of the API: a copy of `CreateMotorcycleRequestValidator`, so the four
 * are told at once and nothing is sent. The API has the last word, and the year of "today" is the one of the browser (D249).
 */
export function check({ identifier, year, model, plate }: Typed, today: Date): Partial<Typed> {
  const nextYear = today.getFullYear() + 1;
  const mistakes = {
    identifier: text('Identifier', identifier, 50),
    year: !year.trim()
      ? 'Year is required'
      : !/^-?\d+$/.test(year.trim())
        ? 'Must be a whole number'
        : Number(year) < 1900 || Number(year) > nextYear
          ? `Year must be between 1900 and ${nextYear}`
          : undefined,
    model: text('Model', model, 100),
    plate: !plate.trim()
      ? 'Plate is required'
      : !/^[A-Z]{3}[0-9][A-Z0-9][0-9]{2}$/.test(plate.toUpperCase().trim())
        ? 'Plate must be in format ABC1234 or ABC1D23'
        : undefined,
  };
  return Object.fromEntries(Object.entries(mistakes).filter(([, sentence]) => sentence));
}

function text(name: string, value: string, most: number): string | undefined {
  if (!value.trim()) {
    return `${name} is required`;
  }
  return value.length > most ? `${name} must not exceed ${most} characters` : undefined;
}
