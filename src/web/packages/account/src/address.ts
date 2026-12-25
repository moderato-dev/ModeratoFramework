const pages = {
  signIn: '/account',
  refused: '/sign-in-refused',
  connectRefused: '/account/connect-refused',
} as const;

/** Which page an address is, and the tenant's path before it (`/t/acme`, or `''`). */
export function pageOf(pathname: string): { page: keyof typeof pages; base: string } {
  const path = pathname.replace(/\/$/, '');
  const page = (['refused', 'connectRefused'] as const).find((name) => path.endsWith(pages[name]));
  const base = path.endsWith(pages[page ?? 'signIn'])
    ? path.slice(0, -pages[page ?? 'signIn'].length)
    : '';
  return { page: page ?? 'signIn', base };
}
