import { createI18n } from '@moderato-dev/i18n';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { vi } from 'vitest';
import { AccountProviders } from '../src/components/AccountProviders.js';
import { createSignInFlow, type SignInState } from '../src/flow.js';
import { accountMessages } from '../src/i18n.js';
import { SignInPage, type SignInPageProps } from '../src/pages/SignInPage.js';

export const state = (step: string, rest: Partial<SignInState> = {}): SignInState => ({
  step,
  hasLocalAccounts: true,
  methods: [],
  ...rest,
});

export const passwordRules = {
  minLength: 12,
  minUniqueCharacters: 1,
  isDigitRequired: true,
  isLowercaseRequired: false,
  isUppercaseRequired: false,
  isSymbolRequired: false,
};

export const ok = (body: SignInState) => Response.json(body);

export const refused = (code: string, status = 400, rest: object = {}, headers = {}) =>
  Response.json({ code, status, ...rest }, { status, headers });

// The page against a server that gives these answers, in this order.
export async function renderSignIn(
  answers: (Response | Error)[],
  {
    language = 'en',
    base = '',
    search = '',
    steps,
  }: { language?: string; base?: string; search?: string } & Pick<SignInPageProps, 'steps'> = {},
) {
  const requests: { method: string; url: string; body: unknown; headers: Headers }[] = [];
  vi.stubGlobal('fetch', (url: string, init: RequestInit) => {
    requests.push({
      method: init.method ?? 'GET',
      url,
      body: typeof init.body === 'string' ? JSON.parse(init.body) : undefined,
      headers: new Headers(init.headers),
    });
    const answer = answers.shift() ?? new Error('no answer left');
    return answer instanceof Error ? Promise.reject(answer) : Promise.resolve(answer);
  });
  const goTo = vi.fn<(url: string) => void>();
  const i18n = await createI18n({ language, namespaces: [accountMessages] });
  render(
    <AccountProviders i18n={i18n} goTo={goTo}>
      <SignInPage appName="Shop" flow={createSignInFlow(base, search)} goTo={goTo} steps={steps} />
    </AccountProviders>,
  );
  await vi.waitFor(() => {
    if (screen.queryByRole('status')) {
      throw new Error('still loading');
    }
  });
  return { requests, goTo, user: userEvent.setup() };
}
