const pages = { signIn: '/account', refused: '/sign-in-refused' } as const;

/** Which page an address is, and the tenant's path before it (`/t/acme`, or `''`). */
export function pageOf(pathname: string): { page: keyof typeof pages; base: string } {
  const path = pathname.replace(/\/$/, '');
  return path.endsWith(pages.refused)
    ? { page: 'refused', base: path.slice(0, -pages.refused.length) }
    : {
        page: 'signIn',
        base: path.endsWith(pages.signIn) ? path.slice(0, -pages.signIn.length) : '',
      };
}
