import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, timeout } from 'rxjs';

import { APP_CONFIG } from '../config/app-config';

export type ApiStatus = 'available' | 'unavailable';

/** The operations of the API, one added by each issue that uses it, with its types written by hand (D233). */
@Injectable({ providedIn: 'root' })
export class ApiClient {
  private readonly http = inject(HttpClient);
  private readonly config = inject(APP_CONFIG);

  health(): Observable<ApiStatus> {
    return this.http
      .get(`${this.config.apiUrl}/health`, { observe: 'response', responseType: 'text' })
      .pipe(
        map(({ status, body }): ApiStatus =>
          status === 200 && body === 'Healthy' ? 'available' : 'unavailable',
        ),
        timeout(5000),
        catchError(() => of('unavailable' as const)),
      );
  }
}
