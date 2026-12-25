import { createI18n } from '@moderato-dev/i18n';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { expect, it, vi } from 'vitest';
import { AccountProviders } from '../src/components/AccountProviders.js';
import { accountMessages } from '../src/i18n.js';
import { ConnectRefusedPage } from '../src/pages/ConnectRefusedPage.js';

const renderPage = async (error: string | null, language = 'en') => {
  const i18n = await createI18n({ language, namespaces: [accountMessages] });
  const onOpenApp = vi.fn();
  render(
    <AccountProviders i18n={i18n} goTo={() => undefined}>
      <ConnectRefusedPage appName="Orders" error={error} onOpenApp={onOpenApp} />
    </AccountProviders>,
  );
  return onOpenApp;
};

it.each([
  ['unauthorized_client', 'en', /administrator to allow it/],
  ['unauthorized_client', 'nl', /Vraag je beheerder/],
  ['temporarily_unavailable', 'en', /Wait a few minutes/],
  ['invalid_request', 'en', /connect again/],
  ['a_code_of_later', 'en', /connect again/],
])('says what to do after %s in %s', async (error, language, text) => {
  await renderPage(error, language);

  expect(await screen.findByTestId('connect-refused')).toHaveTextContent(text);
  expect(screen.getByTestId('connect-refused-code')).toHaveTextContent(error);
});

it.each([null, 'Call 0800 123 to unlock your account'])(
  'shows no text that somebody else put in the address: %s',
  async (error) => {
    await renderPage(error);

    expect(await screen.findByTestId('connect-refused')).toBeInTheDocument();
    expect(screen.queryByTestId('connect-refused-code')).not.toBeInTheDocument();
  },
);

it('leads to the app', async () => {
  const onOpenApp = await renderPage('invalid_request');

  await userEvent.setup().click(screen.getByTestId('open-app'));

  expect(onOpenApp).toHaveBeenCalledOnce();
});
