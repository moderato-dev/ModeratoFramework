import type { PasswordRules } from './passwordRules.js';
import { request, type Answer } from './request.js';

/** The link of a mail: who it is for and its token. */
export interface MailLink {
  userId: string;
  token: string;
  newEmail: string;
}

/** The API of `Moderato.Modules.Identity.AccountMail`. */
export interface AccountMail {
  forgotPassword: (email: string) => Promise<Answer<void>>;
  passwordRules: () => Promise<Answer<PasswordRules>>;
  resetPassword: (link: MailLink, newPassword: string) => Promise<Answer<void>>;
  confirmEmail: (link: MailLink) => Promise<Answer<void>>;
}

export const invalidLink = 'identity.link-invalid';

/** `base`: the tenant's path (`/t/acme`) or `''`. */
export function createAccountMail(base: string): AccountMail {
  const account = `${base}/api/moderato/identity/account`;
  return {
    forgotPassword: (email) => request(`${account}/forgot-password`, { email }),
    passwordRules: () => request(`${account}/reset-password`),
    resetPassword: ({ userId, token }, newPassword) =>
      request(`${account}/reset-password`, { userId, token, newPassword }),
    confirmEmail: ({ userId, token, newEmail }) =>
      request(`${account}/email/confirm`, { userId, token, newEmail }),
  };
}

export function mailLinkOf(search: string): MailLink {
  const query = new URLSearchParams(search);
  return {
    userId: query.get('userId') ?? '',
    token: query.get('token') ?? '',
    newEmail: query.get('newEmail') ?? '',
  };
}
