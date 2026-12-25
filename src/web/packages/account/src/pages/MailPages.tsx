import { useState } from 'react';
import { createAccountMail, mailLinkOf } from '../accountMail.js';
import { pages } from '../address.js';
import { ConfirmEmailPage } from './ConfirmEmailPage.js';
import { ForgotPasswordPage } from './ForgotPasswordPage.js';
import { ResetPasswordPage } from './ResetPasswordPage.js';

export interface MailPagesProps {
  page: 'forgotPassword' | 'resetPassword' | 'confirmEmail';
  appName: string;
  /** The tenant's path (`/t/acme`) or `''`. */
  base: string;
  search: string;
  goTo: (url: string) => void;
}

/** The pages of the account mails (`Moderato.Modules.Identity.AccountMail`). */
export function MailPages({ page, appName, base, search, goTo }: MailPagesProps) {
  const [mail] = useState(() => createAccountMail(base));
  const link = mailLinkOf(search);
  if (page === 'forgotPassword') {
    return (
      <ForgotPasswordPage
        appName={appName}
        mail={mail}
        onSignIn={() => {
          goTo(`${base}${pages.signIn}${search}`);
        }}
      />
    );
  }
  if (page === 'confirmEmail') {
    return (
      <ConfirmEmailPage
        appName={appName}
        mail={mail}
        link={link}
        onOpenApp={() => {
          goTo(`${base}/`);
        }}
      />
    );
  }
  return (
    <ResetPasswordPage
      appName={appName}
      mail={mail}
      link={link}
      onSignIn={() => {
        goTo(`${base}${pages.signIn}`);
      }}
      onForgot={() => {
        goTo(`${base}${pages.forgotPassword}`);
      }}
    />
  );
}
