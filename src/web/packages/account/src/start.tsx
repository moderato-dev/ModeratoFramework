import { createI18n, pickLanguage } from '@moderato-dev/i18n';
import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { pageOf } from './address.js';
import { AccountProviders } from './components/AccountProviders.js';
import { createSignInFlow } from './flow.js';
import { accountMessages } from './i18n.js';
import { createInvitation } from './invitation.js';
import { ConnectRefusedPage } from './pages/ConnectRefusedPage.js';
import { InvitationPage } from './pages/InvitationPage.js';
import { MailPages } from './pages/MailPages.js';
import { RefusedPage } from './pages/RefusedPage.js';
import { SignInPage } from './pages/SignInPage.js';
import type { SignInStep } from './step.js';

export interface StartAccountOptions {
  /** Shown above the card and in the title of the page. */
  appName: string;
  /** The app's languages, the base first (`languages.json`). */
  languages: readonly string[];
  /** The steps that Moderato packages add, by their name on the server. */
  steps?: Readonly<Record<string, SignInStep>>;
  /** Element to render into; default `#root`. */
  container?: Element;
}

const hasTexts = (language: string) =>
  Object.hasOwn(accountMessages.languages, language.split('-')[0] ?? '');

const goTo = (url: string) => {
  window.location.replace(url); // Back never returns to a finished sign-in
};

/** Starts the page of the address (`/account`, `/account/reset-password`, …) in the user's language and colour scheme. */
export async function startAccount(options: StartAccountOptions): Promise<void> {
  const { appName, languages, steps } = options;
  const root = options.container ?? document.getElementById('root');
  if (!root) {
    throw new Error('startAccount needs a container element (default #root).');
  }

  const i18n = await createI18n({
    language: pickLanguage(languages.filter(hasTexts)),
    baseLanguage: 'en',
    namespaces: [accountMessages],
  });
  document.documentElement.lang = i18n.language;
  const { page, base } = pageOf(window.location.pathname);
  const flow = createSignInFlow(base, window.location.search);
  const invitation = createInvitation(base, window.location.hash, flow);
  createRoot(root).render(
    <StrictMode>
      <AccountProviders i18n={i18n} goTo={goTo}>
        {page === 'connectRefused' && (
          <ConnectRefusedPage
            appName={appName}
            error={new URLSearchParams(window.location.search).get('error')}
            onOpenApp={() => {
              goTo(`${base}/`);
            }}
          />
        )}
        {page === 'refused' && (
          <RefusedPage
            appName={appName}
            hasFailed={new URLSearchParams(window.location.search).get('reason') === 'failed'}
            onStartAgain={() => {
              goTo(`${base}/account`);
            }}
          />
        )}
        {page === 'signIn' && (
          <SignInPage appName={appName} flow={flow} goTo={goTo} steps={steps} />
        )}
        {(page === 'forgotPassword' || page === 'resetPassword' || page === 'confirmEmail') && (
          <MailPages
            page={page}
            appName={appName}
            base={base}
            search={window.location.search}
            goTo={goTo}
          />
        )}
        {page === 'acceptInvitation' && (
          <InvitationPage
            appName={appName}
            invitation={invitation}
            isRefused={new URLSearchParams(window.location.search).has('refused')}
            goTo={goTo}
            onSignIn={() => {
              goTo(`${base}/account`);
            }}
          />
        )}
      </AccountProviders>
    </StrictMode>,
  );
}
