import { createI18n } from '@moderato-dev/i18n';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { AccountProviders } from '../src/components/AccountProviders.js';
import { accountMessages } from '../src/i18n.js';
import { MailPages, type MailPagesProps } from '../src/pages/MailPages.js';
import { passwordRules, refused } from './render.js';

const link = '?userId=u1&token=a%2Bb&newEmail=new%40contoso.test';
const api = '/t/acme/api/moderato/identity/account';
const done = () => new Response(null, { status: 204 });

// The page against a server that answers a POST with these answers, in this order.
async function open(page: MailPagesProps['page'], search: string, ...answers: Response[]) {
  const posts: [string, unknown][] = [];
  vi.stubGlobal('fetch', (url: string, init: RequestInit) => {
    if (init.method !== 'POST') {
      return Promise.resolve(Response.json(passwordRules));
    }
    posts.push([url, JSON.parse(init.body as string)]);
    const answer = answers.shift();
    return answer ? Promise.resolve(answer) : Promise.reject(new Error('no connection'));
  });
  const goTo = vi.fn<(url: string) => void>();
  const i18n = await createI18n({ language: 'en', namespaces: [accountMessages] });
  render(
    <AccountProviders i18n={i18n} goTo={goTo}>
      <MailPages page={page} appName="Shop" base="/t/acme" search={search} goTo={goTo} />
    </AccountProviders>,
  );
  return { posts, goTo, user: userEvent.setup() };
}

describe('forgot password', () => {
  it('asks the mail and says the same for every address', async () => {
    const { posts, goTo, user } = await open('forgotPassword', '?returnUrl=%2Forders', done());

    await user.type(await screen.findByTestId('email'), ' ann@contoso.test {Enter}');

    expect(await screen.findByTestId('reset-mail-sent')).toHaveTextContent(
      'If ann@contoso.test has an account',
    );
    expect(posts).toEqual([[`${api}/forgot-password`, { email: 'ann@contoso.test' }]]);
    await user.click(screen.getByTestId('back-to-sign-in'));
    expect(goTo).toHaveBeenCalledWith('/t/acme/account?returnUrl=%2Forders');
  });

  it('sends nothing for a text that is no address', async () => {
    const { posts, user } = await open('forgotPassword', '');

    await user.type(await screen.findByTestId('email'), 'ann{Enter}');

    expect(screen.getByTestId('email')).toHaveAccessibleDescription(/Enter an email address/);
    expect(posts).toEqual([]);
  });

  it.each([
    ['a lost connection', undefined, 'This does not work now'],
    ['a rate limit', refused('', 429, {}, { 'Retry-After': '42' }), 'Wait 42 seconds'],
  ])('shows %s', async (_, answer, text) => {
    const { user } = await open('forgotPassword', '', ...(answer ? [answer] : []));

    await user.type(await screen.findByTestId('email'), 'ann@contoso.test{Enter}');

    expect(await screen.findByTestId('sign-in-problem')).toHaveTextContent(text);
  });
});

describe('a new password', () => {
  const type = async (user: Awaited<ReturnType<typeof open>>['user'], password: string) => {
    await user.type(await screen.findByTestId('new-password'), password);
    await user.type(screen.getByTestId('repeat-password'), `${password}{Enter}`);
  };

  it('is saved with the link of the mail', async () => {
    const { posts, goTo, user } = await open('resetPassword', link, done());

    await vi.waitFor(() => {
      expect(screen.getByTestId('new-password')).toHaveAccessibleDescription(/12 characters/);
    });
    await type(user, 'own-secret-12');

    expect(await screen.findByTestId('password-reset')).toBeInTheDocument();
    expect(posts).toEqual([
      [`${api}/reset-password`, { userId: 'u1', token: 'a+b', newPassword: 'own-secret-12' }],
    ]);
    await user.click(screen.getByTestId('back-to-sign-in'));
    expect(goTo).toHaveBeenCalledWith('/t/acme/account');
  });

  it('that breaks a rule is refused at the field, in the language of the user', async () => {
    const { user } = await open(
      'resetPassword',
      link,
      refused('identity.new-password-refused', 400, {
        parameters: { rules: ['PasswordRequiresDigit', 'AppRule'], reason: 'Not the app name.' },
      }),
    );

    await type(user, 'secret');

    await vi.waitFor(() => {
      expect(screen.getByTestId('new-password')).toHaveAccessibleDescription(
        /At least one digit\. Not the app name\./,
      );
    });
    expect(screen.queryByTestId('sign-in-problem')).not.toBeInTheDocument();
  });

  it('that is empty is not sent', async () => {
    const { posts, user } = await open('resetPassword', link);

    await user.click(await screen.findByTestId('change-password'));

    expect(screen.getByTestId('new-password')).toHaveAccessibleDescription(/Enter a new password/);
    expect(posts).toEqual([]);
  });

  it('with an old link leads to a new mail', async () => {
    const { goTo, user } = await open('resetPassword', link, refused('identity.link-invalid'));

    await type(user, 'own-secret-12');
    await user.click(await screen.findByTestId('forgot-password'));

    expect(goTo).toHaveBeenCalledWith('/t/acme/account/forgot-password');
  });

  it('needs the link of a mail', async () => {
    await open('resetPassword', '');

    expect(await screen.findByTestId('link-invalid')).toBeInTheDocument();
  });
});

describe('a new address', () => {
  it('is confirmed only when the user says so', async () => {
    const { posts, goTo, user } = await open('confirmEmail', link, done());
    expect(await screen.findByTestId('new-email')).toHaveTextContent('new@contoso.test');
    expect(posts).toEqual([]);

    await user.click(screen.getByTestId('confirm-email'));

    expect(await screen.findByTestId('email-confirmed')).toHaveTextContent('new@contoso.test');
    expect(posts).toEqual([
      [`${api}/email/confirm`, { userId: 'u1', token: 'a+b', newEmail: 'new@contoso.test' }],
    ]);
    await user.click(screen.getByTestId('open-app'));
    expect(goTo).toHaveBeenCalledWith('/t/acme/');
  });

  it('with an old link says how to ask again', async () => {
    const { user } = await open('confirmEmail', link, refused('identity.link-invalid'));

    await user.click(await screen.findByTestId('confirm-email'));

    expect(await screen.findByTestId('link-invalid')).toHaveTextContent('account page');
  });
});
