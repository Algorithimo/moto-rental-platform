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
export const UNEXPECTED = 'An error occurred while processing your request';

/**
 * No answer: the connection was lost, the limit of time passed, or a success came that cannot be read. After a registration,
 * each of these leaves open whether it was done.
 */
export function refusalOf(error: unknown): Refusal | { answered: false } {
  if (!(error instanceof HttpErrorResponse) || error.status < 400) {
    return { answered: false };
  }
  const { detail, errors = {} } = (error.error ?? {}) as Problem;
  const fields = Object.fromEntries(Object.entries(errors).map(([name, [first]]) => [name, first]));
  return { answered: true, sentence: detail ?? (Object.keys(fields).length ? undefined : UNEXPECTED), fields };
}

/** The one sentence of a read that brought nothing: the first that the API said, or the general one. */
export function sentenceOf(error: unknown): string {
  const refusal = refusalOf(error);
  return (refusal.answered && (refusal.sentence ?? Object.values(refusal.fields)[0])) || UNEXPECTED;
}
