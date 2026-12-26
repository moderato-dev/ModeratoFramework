import { createI18n } from '@moderato-dev/i18n';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { AccountProviders } from '../src/components/AccountProviders.js';
import { createSignInFlow } from '../src/flow.js';
import { accountMessages } from '../src/i18n.js';
import { createInvitation, invalidInvitation } from '../src/invitation.js';
import { InvitationPage } from '../src/pages/InvitationPage.js';
import { ok, passwordRules, refused, state } from './render.js';

const api = '/t/acme/api/moderato/identity/account/invitation';
const signInPath = '/t/acme/bff/login?returnUrl=%2Ft%2Facme%2F&tenant=t1';
const opened = (rest: object) =>
  Response.json({ email: 'ann@contoso.test', tenantName: 'Acme', ...rest });
const withPassword = () => opened({ signInPath: null, passwordRules });
const done = () => new Response(null, { status: 204 });

async function open(hash: string, answers: Response[], isRefused = false) {
  const posts: [string, unknown][] = [];
  vi.stubGlobal('fetch', (url: string, init: RequestInit) => {
    posts.push([url, JSON.parse(init.body as string)]);
    const answer = answers.shift();
    return answer ? Promise.resolve(answer) : Promise.reject(new Error('no connection'));
  });
  const goTo = vi.fn<(url: string) => void>();
  const onSignIn = vi.fn();
  const i18n = await createI18n({ language: 'en', namespaces: [accountMessages] });
  const flow = createSignInFlow('/t/acme', '');
  render(
    <AccountProviders i18n={i18n} goTo={goTo}>
      <InvitationPage
        appName="Shop"
        invitation={createInvitation('/t/acme', hash, flow)}
        isRefused={isRefused}
        goTo={goTo}
        onSignIn={onSignIn}
      />
    </AccountProviders>,
  );
  return { posts, goTo, onSignIn, user: userEvent.setup() };
}

type User = Awaited<ReturnType<typeof open>>['user'];

async function fillIn(user: User, name: string) {
  if (name) {
    await user.type(await screen.findByTestId('name'), name);
  }
  await user.type(await screen.findByTestId('new-password'), 'correct horse 1');
  await user.type(screen.getByTestId('repeat-password'), 'correct horse 1{Enter}');
}

describe('an invitation', () => {
  it('goes to the provider only after the button', async () => {
    const { posts, goTo, user } = await open('#t1', [opened({ signInPath, passwordRules: null })]);

    expect(await screen.findByTestId('invitation')).toHaveTextContent(
      'You are invited to Acme as ann@contoso.test.',
    );
    expect(posts).toEqual([[api, { token: 't1' }]]);
    expect(goTo).not.toHaveBeenCalled();
    await user.click(screen.getByTestId('accept-invitation'));
    expect(goTo).toHaveBeenCalledWith(signInPath);
  });

  it('makes a local account and signs in with it', async () => {
    const { posts, goTo, user } = await open('#t1', [
      withPassword(),
      done(),
      ok(state('password')),
      ok(state('done', { url: '/t/acme/' })),
    ]);

    await fillIn(user, ' Ann Peeters ');

    await vi.waitFor(() => {
      expect(goTo).toHaveBeenCalledWith('/t/acme/');
    });
    expect(posts.slice(1)).toEqual([
      [
        `${api}/accept`,
        { token: 't1', displayName: 'Ann Peeters', newPassword: 'correct horse 1' },
      ],
      ['/t/acme/bff/sign-in/identifier', { userName: 'ann@contoso.test' }],
      ['/t/acme/bff/sign-in/password', { password: 'correct horse 1' }],
    ]);
  });

  it('goes to the sign-in page when the new account cannot sign in by itself', async () => {
    const { goTo, user } = await open('#t1', [withPassword(), done()]);

    await fillIn(user, 'Ann');

    await vi.waitFor(() => {
      expect(goTo).toHaveBeenCalledWith('/t/acme/account');
    });
  });

  it('asks a name', async () => {
    const { posts, user } = await open('#t1', [withPassword()]);

    await fillIn(user, '');

    expect(screen.getByTestId('name')).toHaveAccessibleDescription(/Enter your name/);
    expect(posts).toHaveLength(1);
  });

  it('says why a password is refused', async () => {
    const { user } = await open('#t1', [
      withPassword(),
      refused('identity.new-password-refused', 400, {
        parameters: { rules: ['PasswordTooShort'], reason: 'Too short.' },
      }),
    ]);

    await fillIn(user, 'Ann');

    await vi.waitFor(() => {
      expect(screen.getByTestId('new-password')).toHaveAccessibleDescription(/12/);
      expect(screen.getByTestId('new-password')).toBeInvalid();
    });
  });

  it.each([
    ['the link has no token', '', []],
    ['the link does not work', '#t1', [refused(invalidInvitation)]],
  ])('says so when %s', async (_, hash, answers) => {
    const { onSignIn, user } = await open(hash, answers);

    expect(await screen.findByTestId('invitation-invalid')).toHaveTextContent('already used');
    await user.click(screen.getByTestId('back-to-sign-in'));
    expect(onSignIn).toHaveBeenCalled();
  });

  it('says so when somebody else used the link meanwhile', async () => {
    const { user } = await open('#t1', [withPassword(), refused(invalidInvitation)]);

    await fillIn(user, 'Ann');

    expect(await screen.findByTestId('invitation-invalid')).toBeInTheDocument();
  });

  it('explains a sign-in that could not accept it, without asking the server', async () => {
    const { posts } = await open('', [], true);

    expect(await screen.findByTestId('invitation-refused')).toHaveTextContent('another email');
    expect(posts).toEqual([]);
  });

  it('shows a lost connection', async () => {
    await open('#t1', []);

    expect(await screen.findByTestId('sign-in-problem')).toHaveTextContent('This does not work');
  });
});
