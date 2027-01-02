import { HttpErrorResponse } from '@angular/common/http';

import { refusalOf } from '../api/refusal';

// The sentences of the API that the screen tells apart by their words (D293); the other refusals go by their status
export const NOT_ACTIVE = 'Rental is not active';
export const HAS_RENTAL = 'Driver already has an active rental';
export const NOT_AVAILABLE = 'Motorcycle is not available';
export const BUSY = 'The motorcycle was changed or deleted by another request. Read it again and repeat the operation';
export const STILL_RUNNING = 'The first request with this Idempotency-Key is still running. Try again in a moment';

export function said(error: unknown, sentence: string): boolean {
  const refusal = refusalOf(error);
  return refusal.answered && refusal.sentence === sentence;
}

/** Whether the answer tells how the request ended, so that its key has nothing more to say (D289). */
export function tellsTheEnd(error: unknown): boolean {
  if (!(error instanceof HttpErrorResponse) || said(error, STILL_RUNNING)) {
    return false;
  }
  return [400, 404, 409, 422].includes(error.status);
}
