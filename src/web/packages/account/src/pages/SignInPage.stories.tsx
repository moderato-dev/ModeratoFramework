import { createI18n, defineNamespace } from '@moderato-dev/i18n';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { AccountProviders } from '../components/AccountProviders.js';
import { connectSteps } from '../connect/index.js';
import type { ConsentQuestion } from '../connect/questions.js';
import type { SignInAnswer, SignInFlow, SignInProblem, SignInState } from '../flow.js';
import english from '../locales/en.json' with { type: 'json' };
import dutch from '../locales/nl.json' with { type: 'json' };
import { twoFactorSteps } from '../two-factor/index.js';
import { ConnectRefusedPage } from './ConnectRefusedPage.js';
import { RefusedPage } from './RefusedPage.js';
import { SignInPage } from './SignInPage.js';

// Not through the lazy imports of `accountMessages`: a development server answers those with JavaScript, not JSON.
const accountMessages = defineNamespace('account', { en: () => english, nl: () => dutch });
const inEnglish = await createI18n({ language: 'en', namespaces: [accountMessages] });
const inDutch = await createI18n({ language: 'nl', namespaces: [accountMessages] });

const answered = (answer: SignInAnswer) => () => Promise.resolve(answer);

// A server that stays at one step.
const at = (step: string, rest: Partial<SignInState> = {}): SignInFlow => {
  const answer = answered({ state: { step, hasLocalAccounts: true, methods: [], ...rest } });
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

// The step, with the answer to what was sent there.
const refusing = (flow: SignInFlow, problem: SignInProblem): SignInFlow => ({
  ...flow,
  show: async () => ({ ...(await flow.show()), problem }),
});

const steps = { ...connectSteps, ...twoFactorSteps };

const page = (flow: SignInFlow, language = inEnglish) => (
  <AccountProviders i18n={language} goTo={() => undefined}>
    <SignInPage appName="Contoso Orders" flow={flow} goTo={() => undefined} steps={steps} />
  </AccountProviders>
);

const methods = [
  { name: 'Moderato.Bff.OpenIdConnect', displayName: 'Contoso', url: '/bff/login' },
  { name: 'windows', displayName: 'Windows', url: '/bff/login?scheme=windows' },
];
const password = at('password', { userName: 'ann@contoso.com' });
const withForgotPassword = at('password', {
  userName: 'ann@contoso.com',
  forgotPasswordUrl: '/account/forgot-password',
});
const rules = {
  minLength: 12,
  minUniqueCharacters: 1,
  isDigitRequired: true,
  isLowercaseRequired: false,
  isUppercaseRequired: false,
  isSymbolRequired: false,
};
const changePassword = at('change-password', { userName: 'ann@contoso.com', data: rules });

const meta: Meta = { title: 'Sign-in', parameters: { layout: 'fullscreen' } };
export default meta;

export const FirstPage: StoryObj = { render: () => page(at('identifier', { methods })) };

export const FirstPageWithPasskeys: StoryObj = {
  render: () => page(at('identifier', { hasPasskeys: true })),
};

export const ContinueAs: StoryObj = {
  render: () =>
    page(
      at('identifier', {
        methods,
        hasLocalAccounts: false,
        continueAs: { name: 'Ann Peeters', url: '/bff/login' },
      }),
    ),
};

export const Password: StoryObj = { render: () => page(password) };

export const PasswordWithForgotLink: StoryObj = { render: () => page(withForgotPassword) };

export const PasswordInDutch: StoryObj = { render: () => page(password, inDutch) };

export const WrongPassword: StoryObj = {
  render: () => page(refusing(password, { code: 'bff.credentials-refused' })),
};

export const TooManyAttempts: StoryObj = {
  render: () =>
    page(refusing(password, { code: 'bff.sign-in-rate-limited', retryAfterSeconds: 42 })),
};

export const ChangePassword: StoryObj = { render: () => page(changePassword) };

export const ChangePasswordRefused: StoryObj = {
  render: () =>
    page(
      refusing(changePassword, {
        code: 'bff.password-refused',
        reasons: [{ code: 'PasswordUnchanged', description: '' }],
      }),
    ),
};

export const NoConnection: StoryObj = {
  render: () => {
    const flow = at('identifier');
    return page({ ...flow, show: answered({ problem: { code: 'unknown' } }) });
  },
};

export const TooManyRequests: StoryObj = {
  render: () => {
    const problem = { code: 'unknown', isRateLimited: true, retryAfterSeconds: 42 };
    return page({ ...at('identifier'), show: answered({ problem }) });
  },
};

export const Refused: StoryObj = {
  render: () => (
    <AccountProviders i18n={inEnglish} goTo={() => undefined}>
      <RefusedPage appName="Contoso Orders" onStartAgain={() => undefined} />
    </AccountProviders>
  ),
};

export const SignInFailed: StoryObj = {
  render: () => (
    <AccountProviders i18n={inEnglish} goTo={() => undefined}>
      <RefusedPage appName="Contoso Orders" reason="failed" onStartAgain={() => undefined} />
    </AccountProviders>
  ),
};

const connectRefused = (error: string, language = inEnglish) => (
  <AccountProviders i18n={language} goTo={() => undefined}>
    <ConnectRefusedPage appName="Contoso Orders" error={error} onOpenApp={() => undefined} />
  </AccountProviders>
);

export const ConnectNotAllowed: StoryObj = {
  render: () => connectRefused('unauthorized_client', inDutch),
};

export const ConnectWrongRequest: StoryObj = { render: () => connectRefused('invalid_request') };

const consent: ConsentQuestion = {
  application: {
    name: 'Claude Code',
    publishedBy: 'claude.ai',
    redirectHost: 'localhost',
    isVerified: true,
  },
  userName: 'Ann Peeters',
  tenant: 'Contoso',
  canChooseTenant: true,
  groups: [
    {
      name: 'read',
      title: 'Look at orders',
      description: 'Orders, customers and prices.',
      isSelected: true,
      isNew: false,
    },
    {
      name: 'propose',
      title: 'Prepare orders',
      description: 'You still approve them yourself.',
      isSelected: true,
      isNew: false,
    },
  ],
};

export const Consent: StoryObj = { render: () => page(at('consent', { data: consent })) };

export const ConsentNotVerified: StoryObj = {
  render: () =>
    page(
      at('consent', {
        data: {
          ...consent,
          application: {
            name: 'Claude Code',
            publishedBy: null,
            redirectHost: 'tools.example',
            isVerified: false,
          },
          tenant: null,
          canChooseTenant: false,
        } satisfies ConsentQuestion,
      }),
      inDutch,
    ),
};

export const ConsentAskedAgain: StoryObj = {
  render: () => {
    const [read, propose] = consent.groups.map((group) => ({ ...group, isSelected: true }));
    const decide = { name: 'decide', title: 'Approve orders', description: null };
    const groups = [
      read,
      { ...propose, isSelected: false },
      { ...decide, isSelected: true, isNew: true },
    ];
    return page(at('consent', { data: { ...consent, groups } }));
  },
};

const tenants = [
  { id: '0193f000-0000-7000-8000-00000000000a', name: 'Contoso' },
  { id: '0193f000-0000-7000-8000-00000000000b', name: 'Fabrikam' },
];

export const ChooseTenant: StoryObj = {
  render: () => page(at('choose-tenant', { data: { tenants } })),
};

export const ChooseUnknownTenant: StoryObj = {
  render: () =>
    page(
      refusing(at('choose-tenant', { data: { tenants: [] } }), {
        code: 'authorization-server.tenant-not-found',
      }),
    ),
};

const secondStep = {
  hasAuthenticator: true,
  hasPasskey: true,
  hasRecoveryCodes: true,
  hasMailReset: true,
  hasPhoneReset: true,
};

export const SecondStep: StoryObj = { render: () => page(at('two-factor', { data: secondStep })) };

export const SecondStepRefused: StoryObj = {
  render: () => {
    const data = { ...secondStep, hasPasskey: false, hasMailReset: false, hasPhoneReset: false };
    const refused = { code: 'identity.second-step-refused' };
    return page(refusing(at('two-factor', { data }), refused), inDutch);
  },
};

export const ResetCodeByMail: StoryObj = {
  render: () => page(at('two-factor', { data: { ...secondStep, codeSentBy: 'mail' } })),
};

const setUp = { canAddPasskey: true, isSetUp: false };

export const SetUpSecondStep: StoryObj = {
  render: () => page(at('set-up-two-factor', { data: setUp })),
};

export const SetUpAuthenticator: StoryObj = {
  render: () => {
    const key = 'JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP';
    const uri = `otpauth://totp/Contoso%20Orders:ann?secret=${key}&issuer=Contoso%20Orders`;
    return page(at('set-up-two-factor', { data: { ...setUp, canAddPasskey: false, key, uri } }));
  },
};

const recoveryCodes = [
  'k7m2-p9xw-3hqa-t6rd',
  'b4n8-q2zc-7jye-m5sf',
  'w3kd-h6tp-9xra-c2ne',
  'f8yq-s4mj-5bwz-d7hk',
];

export const RecoveryCodesOnce: StoryObj = {
  render: () => page(at('set-up-two-factor', { data: { ...setUp, isSetUp: true, recoveryCodes } })),
};
