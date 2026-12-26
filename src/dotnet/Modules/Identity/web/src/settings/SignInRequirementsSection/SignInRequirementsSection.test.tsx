import { tenantSettings } from '@moderato-dev/shell';
import { createI18n } from '@moderato-dev/i18n';
import { testApp } from '@moderato-dev/shell/testing';
import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { identityMessages, signInRequirementsSettingsSection } from '../../index.js';

const teacher = { role: 'teacher', name: 'Teacher', hasSecondStep: true, isFixed: true };
const board = { role: 'board', name: 'Board', hasSecondStep: false, isFixed: false };

async function show(refusal?: object) {
  const changes: unknown[] = [];
  let roles = [teacher, board];
  const fetch = async (request: Request): Promise<Response> => {
    if (request.method !== 'PUT') {
      return Response.json({ roles });
    }
    const change = (await request.json()) as { secondStepRoles: string[] };
    changes.push(change);
    if (refusal) {
      return Response.json(refusal, {
        status: 401,
        headers: { 'content-type': 'application/problem+json' },
      });
    }
    roles = roles.map((role) => ({
      ...role,
      hasSecondStep: change.secondStepRoles.includes(role.role),
    }));
    return new Response(null, { status: 204 });
  };
  const { element } = testApp({
    features: [tenantSettings([signInRequirementsSettingsSection])],
    fetch,
    path: '/settings/sign-in-requirements',
    i18n: await createI18n({ language: 'en', namespaces: [identityMessages] }),
    user: { permissions: ['bff.settings.manage-tenant'] },
  });
  render(element);
  await screen.findByTestId('sign-in-requirement-board');
  return changes;
}

const checkbox = (role: string) =>
  screen.getByTestId<HTMLInputElement>(`sign-in-requirement-${role}`);

describe('Which roles need a second step', () => {
  it('adds a role to those of the app', async () => {
    const changes = await show();

    await userEvent.click(checkbox('board'));
    await userEvent.click(screen.getByTestId('sign-in-requirements-save'));

    await waitFor(() => {
      expect(changes).toEqual([{ secondStepRoles: ['teacher', 'board'] }]);
      expect(checkbox('board')).toBeChecked();
      expect(screen.getByTestId('sign-in-requirements-save')).toBeDisabled();
    });
  });

  it('selects the role whose name is clicked', async () => {
    await show();

    const label = checkbox('board').labels?.[0];
    expect(label).toHaveTextContent('Board');
    await userEvent.click(label ?? document.body);

    expect(checkbox('board')).toBeChecked();
  });

  it('shows a requirement of the app, which nobody takes away here', async () => {
    await show();

    expect(checkbox('teacher')).toBeChecked();
    expect(checkbox('teacher')).toBeDisabled();
  });

  it('says why nothing was saved', async () => {
    await show({
      status: 401,
      title: 'Unauthorized',
      detail: 'This needs a second step.',
      parameters: { stepUp: 'second-step' },
    });

    await userEvent.click(checkbox('board'));
    await userEvent.click(screen.getByTestId('sign-in-requirements-save'));

    expect(await screen.findByTestId('sign-in-requirements-problem')).toHaveTextContent(
      'This needs a second step.',
    );
    expect(checkbox('board')).toBeChecked();
  });
});
