/** The addresses the host serves (`Moderato.Hosting`). */
export const pages = {
  signIn: '/account',
  refused: '/sign-in-refused',
  connectRefused: '/account/connect-refused',
  forgotPassword: '/account/forgot-password',
  resetPassword: '/account/reset-password',
  confirmEmail: '/account/confirm-email',
  acceptInvitation: '/account/accept-invitation',
} as const;

/** Which page an address is, and the tenant's path before it (`/t/acme`, or `''`). */
export function pageOf(pathname: string): { page: keyof typeof pages; base: string } {
  const path = pathname.replace(/\/$/, '');
  const names = Object.keys(pages) as (keyof typeof pages)[];
  const page = names.find((name) => path.endsWith(pages[name]));
  return page ? { page, base: path.slice(0, -pages[page].length) } : { page: 'signIn', base: '' };
}
