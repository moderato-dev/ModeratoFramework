import { screen, waitFor } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { connectSteps } from '../src/connect/index.js';
import type { ConsentQuestion, PermissionGroup } from '../src/connect/questions.js';
import { ok, refused, renderSignIn, state } from './render.js';

const search = '?returnUrl=%2Fconnect%2Fauthorize%3Fclient_id%3Dx';
const done = () => ok(state('done', { url: '/connect/authorize?client_id=x' }));

const group = (name: string, title: string, change: Partial<PermissionGroup> = {}) => ({
  name,
  title,
  description: null,
  isSelected: true,
  isNew: false,
  ...change,
});

const question: ConsentQuestion = {
  application: {
    name: 'Claude Code',
    publishedBy: 'claude.ai',
    redirectHost: 'localhost',
    isVerified: true,
  },
  userName: 'Ann',
  tenant: 'Acme',
  canChooseTenant: true,
  groups: [group('read', 'Look at orders'), group('propose', 'Prepare orders')],
};

const renderConsent = (change: Partial<ConsentQuestion> = {}, ...answers: Response[]) =>
  renderSignIn([ok(state('consent', { data: { ...question, ...change } })), ...answers], {
    steps: connectSteps,
    search,
  });

describe('the consent for an application', () => {
  it('shows who asks, for whom and where the answer goes', async () => {
    await renderConsent();

    expect(screen.getByTestId('application-name')).toHaveTextContent('Claude Code');
    const facts = screen.getByTestId('application-facts');
    expect(facts).toHaveTextContent('claude.ai');
    expect(facts).toHaveTextContent('This computer (localhost)');
    expect(facts).toHaveTextContent('Ann');
    expect(facts).toHaveTextContent('Acme');
    expect(screen.queryByTestId('not-verified')).not.toBeInTheDocument();
    expect(screen.queryByTestId('start-again')).not.toBeInTheDocument();
  });

  it('warns that the name of an unknown application proves nothing', async () => {
    await renderConsent({ application: { ...question.application, isVerified: false } });

    expect(screen.getByTestId('not-verified')).toHaveTextContent('Not verified');
  });

  it('gives only the groups that stay ticked', async () => {
    const { requests, goTo, user } = await renderConsent({}, done());

    await user.click(screen.getByTestId('group-propose'));
    await user.click(screen.getByTestId('consent-allow'));

    await waitFor(() => {
      expect(goTo).toHaveBeenCalledWith('/connect/authorize?client_id=x');
    });
    expect(requests[1]).toMatchObject({
      url: `/bff/sign-in/steps/consent${search}`,
      body: { groups: ['read'] },
    });
  });

  it('starts as the user chose the last time and marks a new group', async () => {
    const groups = [
      group('read', 'Look at orders'),
      group('propose', 'Prepare orders', { isSelected: false }),
      group('decide', 'Approve orders', { isNew: true }),
    ];
    const { requests, user } = await renderConsent({ groups }, done());

    expect(screen.getByTestId('new-decide')).toHaveTextContent('New');
    expect(screen.queryByTestId('new-propose')).not.toBeInTheDocument();
    await user.click(screen.getByTestId('consent-allow'));

    await waitFor(() => {
      expect(requests[1]?.body).toEqual({ groups: ['read', 'decide'] });
    });
  });

  it.each([
    ['consent-refuse', { isRefused: true }],
    ['other-tenant', { isOtherTenant: true }],
  ])('sends only the choice of %s', async (button, body) => {
    const { requests, user } = await renderConsent({}, done());

    await user.click(screen.getByTestId(button));

    await waitFor(() => {
      expect(requests).toHaveLength(2);
    });
    expect(requests[1]?.body).toEqual(body);
  });

  it('says that nothing was chosen', async () => {
    const { user } = await renderConsent(
      {},
      refused('authorization-server.permission-group-required'),
    );

    await user.click(screen.getByTestId('consent-allow'));

    expect(await screen.findByTestId('sign-in-problem')).toHaveTextContent('at least one thing');
  });

  it('offers no other organisation when the app has none', async () => {
    await renderConsent({ tenant: null, canChooseTenant: false });

    expect(screen.queryByTestId('other-tenant')).not.toBeInTheDocument();
  });
});

describe('the choice of the organisation', () => {
  const choose = (...answers: Response[]) =>
    renderSignIn(
      [ok(state('choose-tenant', { data: { tenants: [{ id: '1', name: 'Acme' }] } })), ...answers],
      { steps: connectSteps, search },
    );

  it('takes one the browser is signed in to', async () => {
    const { requests, user } = await choose(done());

    await user.click(screen.getByTestId('tenant-1'));

    await waitFor(() => {
      expect(requests[1]?.body).toEqual({ tenant: '1' });
    });
  });

  it('takes another by its name, and says at the field when it is not known', async () => {
    const { requests, user } = await choose(refused('authorization-server.tenant-not-found'));

    await user.type(screen.getByTestId('tenant-name'), ' globex {Enter}');

    await waitFor(() => {
      expect(screen.getByTestId('tenant-name')).toHaveAccessibleDescription(/is not known/);
    });
    expect(requests[1]?.body).toEqual({ tenant: 'globex' });
    expect(screen.queryByTestId('sign-in-problem')).not.toBeInTheDocument();
  });
});

describe('too many requests', () => {
  it.each([
    ['consent', question, 'consent-allow'],
    ['choose-tenant', { tenants: [{ id: '1', name: 'Acme' }] }, 'tenant-1'],
  ])('at the step %s says when to try again', async (step, data, button) => {
    const limited = refused('rate-limited', 429, {}, { 'Retry-After': '42' });
    const { user } = await renderSignIn([ok(state(step, { data })), limited], {
      steps: connectSteps,
      search,
    });

    await user.click(screen.getByTestId(button));

    expect(await screen.findByTestId('sign-in-problem')).toHaveTextContent('Wait 42 seconds');
    expect(screen.getByTestId(button)).toBeInTheDocument();
  });
});
