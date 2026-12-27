import { createI18n, defineNamespace } from '@moderato-dev/i18n';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { AccountProviders } from '../components/AccountProviders.js';
import type { InvitationLink, OpenedInvitation } from '../invitation.js';
import english from '../locales/en.json' with { type: 'json' };
import dutch from '../locales/nl.json' with { type: 'json' };
import { InvitationPage } from './InvitationPage.js';

// Not through the lazy imports of `accountMessages`: a development server answers those with JavaScript, not JSON.
const accountMessages = defineNamespace('account', { en: () => english, nl: () => dutch });
const inEnglish = await createI18n({ language: 'en', namespaces: [accountMessages] });
const inDutch = await createI18n({ language: 'nl', namespaces: [accountMessages] });

const nothing = () => undefined;
const opened: OpenedInvitation = {
  email: 'ann.peeters@contoso.com',
  tenantName: 'Contoso',
  signInPath: '/bff/login',
  passwordRules: null,
};

const page = (value: OpenedInvitation, language = inEnglish, isRefused = false) => {
  const invitation: InvitationLink = {
    open: () => Promise.resolve({ value }),
    accept: () => Promise.resolve({ value: '/' }),
  };
  return (
    <AccountProviders i18n={language} goTo={nothing}>
      <InvitationPage
        appName="Contoso Orders"
        invitation={invitation}
        isRefused={isRefused}
        goTo={nothing}
        onSignIn={nothing}
      />
    </AccountProviders>
  );
};

const meta: Meta = { title: 'Invitation', parameters: { layout: 'fullscreen' } };
export default meta;

export const WithProvider: StoryObj = { render: () => page(opened) };

export const WithPassword: StoryObj = {
  render: () =>
    page(
      {
        ...opened,
        signInPath: null,
        passwordRules: {
          minLength: 12,
          minUniqueCharacters: 1,
          isDigitRequired: true,
          isLowercaseRequired: false,
          isUppercaseRequired: false,
          isSymbolRequired: false,
        },
      },
      inDutch,
    ),
};

export const Refused: StoryObj = { render: () => page(opened, inEnglish, true) };
