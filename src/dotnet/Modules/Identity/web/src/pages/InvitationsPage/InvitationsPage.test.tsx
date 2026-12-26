import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import type {
  InvitationChoicesResponse,
  InvitationItem,
} from '../../api/generated/identity/index.js';
import { renderAt } from '../../../test/app.js';

const antwerp = '0193f000-0000-7000-8000-0000000000a1';
const open: InvitationItem = {
  invitationId: 'i1',
  email: 'ann@contoso.test',
  roles: [{ role: 'teller', name: 'Teller' }],
  unitId: antwerp,
  unitName: 'Antwerp',
  invitedAt: '2026-12-24T09:30:00+00:00',
  sentAt: '2026-12-24T09:30:00+00:00',
  expiresAt: '2026-12-31T09:30:00+00:00',
  isExpired: false,
};
const expired: InvitationItem = {
  ...open,
  invitationId: 'i2',
  email: 'bob@contoso.test',
  roles: [],
  unitId: null,
  unitName: null,
  isExpired: true,
};
const everyRole: InvitationChoicesResponse = {
  isEverywhere: true,
  roles: [
    { role: 'auditor', name: 'Auditor', isAssignable: true, isAssignableToUnits: false },
    { role: 'teller', name: 'Teller', isAssignable: false, isAssignableToUnits: true },
  ],
};

interface BackendOptions {
  choices?: InvitationChoicesResponse;
  refusal?: { status: number; code: string; detail: string };
}

async function openPage({ choices = everyRole, refusal }: BackendOptions = {}) {
  const changes: string[] = [];
  const fetch = async (request: Request): Promise<Response> => {
    const path = new URL(request.url).pathname.replace(/^.*\/identity/, '');
    if (request.method !== 'GET') {
      changes.push(`${request.method} ${path} ${await request.text()}`.trim());
      return refusal
        ? new Response(JSON.stringify(refusal), {
            status: refusal.status,
            headers: { 'Content-Type': 'application/problem+json' },
          })
        : new Response(null, { status: 204 });
    }
    if (path === '/invitations/choices') {
      return Response.json(choices);
    }
    if (path === '/roles/teller/units') {
      return Response.json({
        items: [{ unitId: antwerp, name: 'Antwerp', above: [] }],
        hasMore: false,
      });
    }
    return Response.json({ items: [open, expired], page: 1, pageSize: 25, totalItems: 2 });
  };
  const page = await renderAt('/users/invitations', { fetch });
  render(page.element);
  await screen.findByTestId('sendAgain-i1');
  return { changes };
}

const invite = async (email: string, ...roles: string[]) => {
  await userEvent.click(screen.getByTestId('invite'));
  await userEvent.type(await screen.findByTestId('invite-email'), email);
  for (const role of roles) {
    await userEvent.click(screen.getByTestId(`invite-role-${role}`));
  }
};

describe('The invitations', () => {
  it('list who is invited, with what and until when', async () => {
    await openPage();

    const table = screen.getByTestId('invitations');
    expect(table).toHaveTextContent('ann@contoso.test');
    expect(table).toHaveTextContent('Teller on Antwerp');
    expect(table).toHaveTextContent('Expired');
  });

  it('can be sent again and withdrawn', async () => {
    const { changes } = await openPage();

    await userEvent.click(screen.getByTestId('sendAgain-i2'));
    await waitFor(() => {
      expect(changes).toEqual(['POST /invitations/i2/send-again']);
    });
    await waitFor(() => {
      expect(screen.getByTestId('withdraw-i1')).toBeEnabled();
    });
    await userEvent.click(screen.getByTestId('withdraw-i1'));
    await waitFor(() => {
      expect(changes).toContain('DELETE /invitations/i1');
    });
  });

  it('select the role whose name is clicked', async () => {
    await openPage();
    await userEvent.click(screen.getByTestId('invite'));

    const teller = await screen.findByTestId('invite-role-teller');
    const label = (teller as HTMLInputElement).labels?.item(0);
    if (!label) {
      throw new Error('the role checkbox has no label');
    }
    expect(label).toHaveTextContent('Teller');
    await userEvent.click(label);

    expect(screen.getByTestId('invite-role-teller')).toBeChecked();
    expect(screen.getByTestId('invite-role-auditor')).not.toBeChecked();
  });

  it('go to an address with roles', async () => {
    const { changes } = await openPage();

    await invite(' cleo@contoso.test ', 'auditor');
    await userEvent.click(screen.getByTestId('invite-submit'));

    await waitFor(() => {
      expect(changes).toEqual([
        'POST /invitations {"email":"cleo@contoso.test","roles":["auditor"],"unitId":null}',
      ]);
    });
    await waitFor(() => {
      expect(screen.queryByTestId('invite-dialog')).not.toBeInTheDocument();
    });
  });

  it('ask the unit of a role that is only for units', async () => {
    const { changes } = await openPage();

    await invite('cleo@contoso.test', 'teller');
    await userEvent.click(screen.getByTestId('invite-submit'));
    await waitFor(() => {
      expect(screen.getByTestId('give-role-unit')).toHaveAccessibleDescription(/Choose a unit/);
    });
    expect(changes).toEqual([]);

    await userEvent.type(screen.getByTestId('give-role-unit'), 'Ant');
    await waitFor(() => {
      expect(screen.getByRole('listbox')).toHaveTextContent('Antwerp');
    });
    await userEvent.keyboard('{ArrowDown}{Enter}');
    await userEvent.click(screen.getByTestId('invite-submit'));

    await waitFor(() => {
      expect(changes).toEqual([
        `POST /invitations {"email":"cleo@contoso.test","roles":["teller"],"unitId":"${antwerp}"}`,
      ]);
    });
  });

  it('need roles that can be given in one place', async () => {
    const { changes } = await openPage();

    await invite('cleo@contoso.test', 'auditor', 'teller');
    await userEvent.click(screen.getByTestId('invite-submit'));

    await waitFor(() => {
      expect(screen.getByTestId('invite-role-teller')).toHaveAccessibleDescription(/in one place/);
    });
    expect(changes).toEqual([]);
  });

  it('need a role from an administrator of a unit', async () => {
    const { changes } = await openPage({ choices: { ...everyRole, isEverywhere: false } });

    await invite('cleo@contoso.test');
    await userEvent.click(screen.getByTestId('invite-submit'));

    await waitFor(() => {
      expect(screen.getByTestId('invite-role-teller')).toHaveAccessibleDescription(
        /at least one role/,
      );
    });
    expect(changes).toEqual([]);
  });

  it('say that an address is already of a user', async () => {
    await openPage({
      refusal: {
        status: 409,
        code: 'identity.invitation-already-user',
        detail: 'This address is already of a user.',
      },
    });

    await invite('ada@contoso.test');
    await userEvent.click(screen.getByTestId('invite-submit'));

    expect(await screen.findByTestId('invite-problem')).toHaveTextContent('already of a user');
  });
});
