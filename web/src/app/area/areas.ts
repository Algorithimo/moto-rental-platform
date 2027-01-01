import { Role } from '../auth/claims';

export interface AreaOf {
  path: string;
  title: string;
  role: Role;
}

/** The areas of each role, in the order of the menu. */
export const AREAS: AreaOf[] = [
  { path: 'motorcycles', title: 'Motorcycles', role: 'admin' },
  { path: 'notifications', title: 'Notifications', role: 'admin' },
  { path: 'rent', title: 'Rent', role: 'driver' },
  { path: 'rentals', title: 'My rentals', role: 'driver' },
  { path: 'registration', title: 'My registration', role: 'driver' },
];
