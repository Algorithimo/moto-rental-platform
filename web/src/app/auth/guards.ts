import { inject } from '@angular/core';
import { CanActivateFn, Router, UrlTree } from '@angular/router';

import { Role } from './claims';
import { Session } from './session';

// The guards choose what to show. Who may do what is decided by the API, at each request.

/** Who is not signed in goes to the sign-in, and comes back to this address. */
export const signedIn: CanActivateFn = (_, { url }) => {
  const session = inject(Session);
  if (session.person()) {
    return true;
  }
  session.keepAddress(url);
  return session.wasSignedIn() ? resume(session, inject(Router)) : inject(Router).parseUrl('/');
};

/** The page of the sign-in is for who has no session. */
export const start: CanActivateFn = () => {
  const session = inject(Session);
  const router = inject(Router);
  if (session.person()) {
    return router.parseUrl(session.firstScreen());
  }
  return session.wasSignedIn() ? resume(session, router) : true;
};

/** The refusal is told to who is signed in. Its address is never one to come back to: the start decides. */
export const refused: CanActivateFn = () => inject(Session).person() !== null || inject(Router).parseUrl('/');

/** "You signed out" and "Your session ended" are said only where that is true: else it is as the start. */
export const signedOut: CanActivateFn = () => {
  const session = inject(Session);
  return !(session.person() || session.wasSignedIn()) || inject(Router).parseUrl('/');
};

export const has =
  (role: Role): CanActivateFn =>
  () =>
    inject(Session).person()?.roles.includes(role) || inject(Router).parseUrl('/signin/forbidden');

/** The browser is leaving the page, so there is nothing to show; or the provider does not answer. */
async function resume(session: Session, router: Router): Promise<false | UrlTree> {
  return (await session.signIn()) ? false : router.parseUrl('/signin/unavailable');
}
