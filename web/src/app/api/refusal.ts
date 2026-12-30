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

export function refusalOf(error: unknown): Refusal {
  const { detail, errors } = (error as HttpErrorResponse).error as Problem;
  return {
    answered: true,
    sentence: detail,
    fields: Object.fromEntries(Object.entries(errors ?? {}).map(([name, [first]]) => [name, first])),
  };
}
