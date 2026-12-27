import { createI18n, defineNamespace } from '@moderato-dev/i18n';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { AccountProviders } from '../components/AccountProviders.js';
import type { SignInFlow, SignInProblem } from '../flow.js';
import type { LinkLoginQuestion } from '../linkLogin.js';
import english from '../locales/en.json' with { type: 'json' };
import dutch from '../locales/nl.json' with { type: 'json' };
import { RefusedPage } from './RefusedPage.js';
import { SignInPage } from './SignInPage.js';

const accountMessages = defineNamespace('account', { en: () => english, nl: () => dutch });
const inEnglish = await createI18n({ language: 'en', namespaces: [accountMessages] });
const inDutch = await createI18n({ language: 'nl', namespaces: [accountMessages] });

const at = (step: string, data: object, problem?: SignInProblem): SignInFlow => {
  const state = { step, hasLocalAccounts: false, methods: [], data };
  const answer = () => Promise.resolve(problem ? { state, problem } : { state });
  return {
    show: answer,
    restart: answer,
    identify: answer,
    checkPassword: answer,
    complete: answer,
    usePasskey: answer,
    completeWithPasskey: answer,
  };
};

const page = (flow: SignInFlow, language = inEnglish) => (
  <AccountProviders i18n={language} goTo={() => undefined}>
    <SignInPage appName="Contoso Orders" flow={flow} goTo={() => undefined} />
  </AccountProviders>
);

const code: LinkLoginQuestion = {
  email: 'ann@contoso.com',
  isCodeNeeded: true,
  oldSignInUrl: null,
  isOtherAccount: false,
};
const oldSignIn = { ...code, isCodeNeeded: false, oldSignInUrl: '/bff/login/prove' };

const meta: Meta = { title: 'Link a login', parameters: { layout: 'fullscreen' } };
export default meta;

export const Code: StoryObj = { render: () => page(at('link-login', code)) };

export const WrongCode: StoryObj = {
  render: () => page(at('link-login', code, { code: 'identity.login-code-wrong' }), inDutch),
};

export const OldSignIn: StoryObj = { render: () => page(at('link-login', oldSignIn)) };

export const OtherAccount: StoryObj = {
  render: () => page(at('link-login', { ...oldSignIn, isOtherAccount: true })),
};

export const MergeUsers: StoryObj = {
  render: () => page(at('merge-users', { name: 'Ann Peeters' })),
};

export const EmailKnown: StoryObj = {
  render: () => (
    <AccountProviders i18n={inEnglish} goTo={() => undefined}>
      <RefusedPage appName="Contoso Orders" reason="email-known" onStartAgain={() => undefined} />
    </AccountProviders>
  ),
};
