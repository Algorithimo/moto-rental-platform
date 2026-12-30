import { Role } from '../auth/claims';

export interface AreaOf {
  path: string;
  title: string;
  role: Role;
  /** A small read of the API, until the screen is built. */
  reads: string;
}

/** The areas of each role, in the order of the menu. The routes and the menu are made from here. */
export const AREAS: AreaOf[] = [
  { path: 'motorcycles', title: 'Motorcycles', role: 'admin', reads: '/api/admin/motorcycles?pageSize=1' },
  { path: 'notifications', title: 'Notifications', role: 'admin', reads: '/api/admin/notifications?pageSize=1' },
  { path: 'rent', title: 'Rent', role: 'driver', reads: '/api/motorcycles/available?pageSize=1' },
  { path: 'rentals', title: 'My rentals', role: 'driver', reads: '/api/motorcycles/available?pageSize=1' },
  { path: 'registration', title: 'My registration', role: 'driver', reads: '/api/motorcycles/available?pageSize=1' },
];
