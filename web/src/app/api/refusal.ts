import { HttpErrorResponse } from '@angular/common/http';

/** What the API said when it refused: the sentence of the whole request, and the first one of each field (ADR 0007). */
export interface Refusal {
  answered: true;
  sentence: string | undefined;
  fields: Record<string, string>;
}

interface Problem {
  detail?: string;
  errors?: Record<string, string[]>;
}

/** The sentence of the API for what nobody expected, said too when what answered was not the API. */
const UNEXPECTED = 'An error occurred while processing your request';

export function refusalOf(error: unknown): Refusal {
  const { detail, errors = {} } = ((error as HttpErrorResponse).error ?? {}) as Problem;
  const fields = Object.fromEntries(Object.entries(errors).map(([name, [first]]) => [name, first]));
  return { answered: true, sentence: detail ?? (Object.keys(fields).length ? undefined : UNEXPECTED), fields };
}
