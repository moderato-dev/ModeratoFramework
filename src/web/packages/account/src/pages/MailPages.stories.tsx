import { createI18n, defineNamespace } from '@moderato-dev/i18n';
import type { Meta, StoryObj } from '@storybook/react-vite';
import type { AccountMail } from '../accountMail.js';
import { AccountProviders } from '../components/AccountProviders.js';
import english from '../locales/en.json' with { type: 'json' };
import dutch from '../locales/nl.json' with { type: 'json' };
import { ConfirmEmailPage } from './ConfirmEmailPage.js';
import { ForgotPasswordPage } from './ForgotPasswordPage.js';
import { ResetPasswordPage } from './ResetPasswordPage.js';

// Not through the lazy imports of `accountMessages`: a development server answers those with JavaScript, not JSON.
const accountMessages = defineNamespace('account', { en: () => english, nl: () => dutch });
const inEnglish = await createI18n({ language: 'en', namespaces: [accountMessages] });
const inDutch = await createI18n({ language: 'nl', namespaces: [accountMessages] });

const accepted = () => Promise.resolve({ value: undefined });
const mail: AccountMail = {
  forgotPassword: accepted,
  passwordRules: () =>
    Promise.resolve({
      value: {
        minLength: 12,
        minUniqueCharacters: 1,
        isDigitRequired: true,
        isLowercaseRequired: false,
        isUppercaseRequired: false,
        isSymbolRequired: false,
      },
    }),
  resetPassword: accepted,
  confirmEmail: accepted,
};
const link = { userId: 'u1', token: 't1', newEmail: 'ann.peeters@contoso.com' };
const nothing = () => undefined;

const meta: Meta = { title: 'Account mails', parameters: { layout: 'fullscreen' } };
export default meta;

export const ForgotPassword: StoryObj = {
  render: () => (
    <AccountProviders i18n={inEnglish} goTo={nothing}>
      <ForgotPasswordPage appName="Contoso Orders" mail={mail} onSignIn={nothing} />
    </AccountProviders>
  ),
};

const resetPassword = (from: typeof link, language = inEnglish) => (
  <AccountProviders i18n={language} goTo={nothing}>
    <ResetPasswordPage
      appName="Contoso Orders"
      mail={mail}
      link={from}
      onSignIn={nothing}
      onForgot={nothing}
    />
  </AccountProviders>
);

export const ResetPassword: StoryObj = { render: () => resetPassword(link, inDutch) };

export const LinkInvalid: StoryObj = { render: () => resetPassword({ ...link, token: '' }) };

export const ConfirmEmail: StoryObj = {
  render: () => (
    <AccountProviders i18n={inEnglish} goTo={nothing}>
      <ConfirmEmailPage appName="Contoso Orders" mail={mail} link={link} onOpenApp={nothing} />
    </AccountProviders>
  ),
};
