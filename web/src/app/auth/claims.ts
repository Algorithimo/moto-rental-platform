const ROLES = ['admin', 'driver'] as const;

export type Role = (typeof ROLES)[number];

/** The name to show, from the ID token. */
export function nameIn(idToken: string): string {
  const { name, preferred_username } = claimsOf(idToken);
  return String(name ?? preferred_username ?? '');
}

/** What the person may see, from the access token. It only chooses what to show: the API checks the token and decides. */
export function rolesIn(accessToken: string): Role[] {
  const { roles } = claimsOf(accessToken);
  return Array.isArray(roles) ? roles.filter((role) => ROLES.includes(role)) : [];
}

function claimsOf(token: string): Record<string, unknown> {
  try {
    const content = atob(token.split('.')[1].replaceAll('-', '+').replaceAll('_', '/'));
    return JSON.parse(new TextDecoder().decode(Uint8Array.from(content, (char) => char.charCodeAt(0)))) ?? {};
  } catch {
    return {};
  }
}
