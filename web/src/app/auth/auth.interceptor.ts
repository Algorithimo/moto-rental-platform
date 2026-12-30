import { HttpErrorResponse, HttpEvent, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, from, Observable, switchMap, throwError } from 'rxjs';

import { APP_CONFIG } from '../config/app-config';
import { Session } from './session';

/**
 * The access token goes to the API and nowhere else. A 401 renews it and repeats the request once, which is safe: what got a 401
 * stored nothing. Who asked receives the last answer, and does not treat 401 or 403: the screen of each is shown from here.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const session = inject(Session);
  const router = inject(Router);
  const token = session.accessToken;
  if (!token || !request.url.startsWith(`${inject(APP_CONFIG).apiUrl}/api/`)) {
    return next(request);
  }

  const send = (value: string | undefined): Observable<HttpEvent<unknown>> =>
    next(request.clone({ setHeaders: { Authorization: `Bearer ${value}` } })).pipe(
      catchError((error: HttpErrorResponse) => {
        if (error.status === 403 && session.person()) {
          void router.navigateByUrl('/signin/forbidden');
        }
        return throwError(() => error);
      }),
    );

  return send(token).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status !== 401) {
        return throwError(() => error);
      }
      return from(session.renew(token)).pipe(
        switchMap((renewal) => {
          if (renewal === 'renewed') {
            return send(session.accessToken).pipe(
              catchError((second: HttpErrorResponse) => {
                if (second.status === 401 && session.person()) {
                  session.end();
                  void router.navigateByUrl('/signin/ended');
                }
                return throwError(() => second);
              }),
            );
          }
          if (renewal !== 'signed-out') {
            void router.navigateByUrl(renewal === 'refused' ? '/signin/ended' : '/signin/unavailable');
          }
          return throwError(() => error);
        }),
      );
    }),
  );
};
