import { render, screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import type { AuditRecordItem } from '../../api/generated/audit/index.js';
import { mailed, northShop, placed, renderAt, unknownScope } from '../../../test/app.js';

describe('The audit log', () => {
  it('tells what happened as a sentence, with who and on which record', async () => {
    render((await renderAt('/audit')).element);

    const table = await screen.findByTestId('audit-records');
    await waitFor(() => {
      expect(table).toHaveTextContent('Placed an order for 2 seats');
    });
    expect(table).toHaveTextContent('Order 12');
    expect(table).toHaveTextContent('Jos Peeters');
    expect(table).toHaveTextContent('System: job mails.send');
    expect(table).toHaveTextContent('Signed in');
    expect(table).toHaveTextContent('System');
    expect(screen.getByTestId('audit-count')).toHaveTextContent('3 events');
  });

  it.each([
    ['has no text', mailed, 'Action without a description'],
    [
      'lacks a value its text needs',
      { ...placed, scopeKey: 'audit.orders.refunded', scopeParameters: {} },
      'Refunded an order',
    ],
    [
      'has a value that is a code',
      {
        ...placed,
        scopeKey: 'audit.security.sign-in-failed',
        scopeParameters: { reason: { kind: 'text', value: 'tenant-suspended' } },
      },
      'Sign-in failed: the tenant is suspended',
    ],
    [
      'has a free text that is a code of another action',
      {
        ...placed,
        scopeKey: 'audit.orders.refunded',
        scopeParameters: { reason: { kind: 'text', value: 'refused' } },
      },
      'Refunded an order: refused',
    ],
    [
      'has an empty value',
      {
        ...placed,
        scopeKey: 'audit.security.roles-changed',
        scopeParameters: {
          added: { kind: 'text', value: '' },
          removed: { kind: 'text', value: 'admin' },
        },
      },
      'Roles changed; added: none; removed: admin',
    ],
  ] satisfies [string, AuditRecordItem, string][])(
    'shows a sentence, never a code, for an action that %s',
    async (_, record, sentence) => {
      render((await renderAt('/audit', { records: [record] })).element);

      const table = await screen.findByTestId('audit-records');
      await waitFor(() => {
        expect(table).toHaveTextContent(sentence);
      });
      expect(table).not.toHaveTextContent('audit.');
    },
  );

  it('sends the filters of the address to the API and drops what is no filter', async () => {
    const { element, searches } = await renderAt(
      '/audit?module=orders&category=read&channel=web&userId=42&occurredFrom=2026-12-01T00%3A00%3A00.000Z&unitId=nonsense',
    );
    render(element);

    await screen.findByTestId('audit-records');
    expect(searches[0]).toEqual({
      module: 'orders',
      category: 'read',
      channel: 'web',
      userId: '42',
      occurredFrom: '2026-12-01T00:00:00.000Z',
      page: 1,
      pageSize: 25,
    });
  });

  it('offers the modules the user may see and filters on the chosen one', async () => {
    const { element, router } = await renderAt('/audit');
    render(element);

    const module = await screen.findByTestId('audit-module');
    expect(
      within(module)
        .getAllByRole('option')
        .map((option) => option.textContent),
    ).toEqual(['All', 'identity', 'orders']);
    await userEvent.selectOptions(module, 'orders');

    await waitFor(() => {
      expect(router.state.location.search).toEqual({ module: 'orders' });
    });
  });

  it('filters on a unit, found by its name', async () => {
    const { element, router } = await renderAt('/audit');
    render(element);

    await userEvent.type(await screen.findByTestId('audit-unitId'), 'North');
    await waitFor(() => {
      expect(screen.getByRole('option')).toHaveTextContent('North / Shop 1');
    });
    await userEvent.click(screen.getByRole('option'));

    await waitFor(() => {
      expect(router.state.location.search).toEqual({ unitId: northShop });
    });
    expect(screen.getByTestId('audit-unitId')).toHaveValue('North / Shop 1');
  });

  it('shows the name of the user in its address', async () => {
    render((await renderAt('/audit?userId=user-42')).element);

    await waitFor(() => {
      expect(screen.getByTestId('audit-userId')).toHaveValue('Jos Peeters');
    });
  });

  it('takes the ID of a user and has no unit filter in an app without names and units', async () => {
    const access = { modules: ['orders'], hasUnits: false, hasUserNames: false };
    const { element, router } = await renderAt('/audit', { access });
    render(element);

    await userEvent.type(await screen.findByTestId('audit-userId'), '7');

    await waitFor(() => {
      expect(router.state.location.search).toEqual({ userId: '7' });
    });
    expect(screen.queryByTestId('audit-unitId')).not.toBeInTheDocument();
  });

  it('opens from a link on the history of one record', async () => {
    const { element, searches } = await renderAt('/orders');
    render(element);

    await userEvent.click(await screen.findByTestId('order-history'));

    await waitFor(() => {
      expect(screen.getByTestId('audit-count')).toHaveTextContent('1 event');
    });
    expect(searches.at(-1)).toMatchObject({
      module: 'orders',
      entityType: 'order',
      entityId: '12',
    });
    expect(screen.getByTestId('audit-entityId')).toHaveValue('12');
  });
});

describe('One action of the audit log', () => {
  it('shows the changed fields, never the values of personal data', async () => {
    render((await renderAt(`/audit?action=${placed.scopeId}`)).element);

    const changes = await screen.findByTestId('audit-changes');
    expect(changes).toHaveTextContent('Order 12 · Changed');
    expect(changes).toHaveTextContent('StateEmptyPlaced');
    expect(changes).toHaveTextContent('buyerNot shown: personal data');
    expect(changes).toHaveTextContent('lines.quantity (3)12,000');
  });

  it('tells who and where, and who started a job', async () => {
    const { element } = await renderAt(`/audit?action=${placed.scopeId}`);
    const { unmount } = render(element);
    const origin = await screen.findByTestId('audit-origin');
    expect(origin).toHaveTextContent('Jos Peeters');
    expect(origin).toHaveTextContent('North / Shop 1');
    unmount();

    render((await renderAt(`/audit?action=${mailed.scopeId}`)).element);
    expect(await screen.findByTestId('audit-origin')).toHaveTextContent('Started byJos Peeters');
  });

  it('shows what followed from it and goes there', async () => {
    const { element, router } = await renderAt(`/audit?action=${placed.scopeId}`);
    render(element);

    const tree = await screen.findByTestId('audit-tree');
    const [first, second] = within(tree).getAllByRole('row');
    expect(first).toHaveAttribute('aria-level', '1');
    expect(second).toHaveAttribute('aria-level', '2');
    expect(second).toHaveTextContent('Action without a description');
    await userEvent.click(second as HTMLElement);

    await waitFor(() => {
      expect(router.state.location.search).toEqual({ action: mailed.scopeId });
    });
    expect(await screen.findByTestId('audit-changes')).toHaveTextContent('mail 7 · Created');
  });

  it('says so when it does not exist or may not be seen', async () => {
    render((await renderAt(`/audit?action=${unknownScope}`)).element);

    expect(await screen.findByTestId('audit-not-found')).toBeInTheDocument();
  });
});
