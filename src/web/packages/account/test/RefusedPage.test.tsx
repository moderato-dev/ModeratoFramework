import { createI18n } from '@moderato-dev/i18n';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { expect, it, vi } from 'vitest';
import { AccountProviders } from '../src/components/AccountProviders.js';
import { accountMessages } from '../src/i18n.js';
import { RefusedPage } from '../src/pages/RefusedPage.js';

const renderPage = async (hasFailed: boolean, language = 'en') => {
  const i18n = await createI18n({ language, namespaces: [accountMessages] });
  const onStartAgain = vi.fn();
  render(
    <AccountProviders i18n={i18n} goTo={() => undefined}>
      <RefusedPage appName="Orders" hasFailed={hasFailed} onStartAgain={onStartAgain} />
    </AccountProviders>,
  );
  return onStartAgain;
};

it('sends a refused user to the administrator', async () => {
  await renderPage(false);

  expect(await screen.findByTestId('sign-in-refused')).toHaveTextContent(/administrator/);
});

it.each([
  ['en', /start again/],
  ['nl', /begin opnieuw/],
])('blames nobody when the sign-in broke down, in %s', async (language, text) => {
  const onStartAgain = await renderPage(true, language);

  expect(await screen.findByTestId('sign-in-failed')).toHaveTextContent(text);
  await userEvent.setup().click(screen.getByTestId('start-again'));
  expect(onStartAgain).toHaveBeenCalledOnce();
});
