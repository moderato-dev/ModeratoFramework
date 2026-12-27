import { useApiMutation } from '@moderato-dev/api';
import { Checkbox, TextField } from '@moderato-dev/ui-contracts/components';
import { act, render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { z } from 'zod/mini';
import {
  lazyPage,
  SettingField,
  SettingsForm,
  tenantSettings,
  type SettingOrigin,
  type SettingsFormApi,
} from '../src/index.js';
import { testApp } from '../src/testing.js';

const schema = z.object({
  sender: z.string().check(z.trim(), z.minLength(1, 'Enter a sender.')),
  isDaily: z.boolean(),
  note: z.string(),
});
type Values = z.output<typeof schema>;
type Change = { [K in keyof Values]: Values[K] | null };

const byApp: SettingOrigin = { setIn: 'App', lockedBy: null };
const byTenant: SettingOrigin = { setIn: 'Tenant', lockedBy: null };
const locked: SettingOrigin = { setIn: 'Platform', lockedBy: 'Platform' };

interface Options {
  sender?: SettingOrigin;
  isDaily?: SettingOrigin;
  isReadOnly?: boolean;
  save?: (change: Change) => Promise<void>;
}

async function renderForm({
  sender = byApp,
  isDaily = byApp,
  isReadOnly = false,
  save = () => Promise.resolve(),
}: Options = {}) {
  function MailForm() {
    const [values, setValues] = useState<Values>({ sender: 'Shop', isDaily: true, note: 'Kept' });
    const saving = useApiMutation(async (change: Change) => {
      await save(change);
      setValues({ ...values, sender: change.sender ?? 'Default' });
    });
    return (
      <SettingsForm
        title="Mail"
        schema={schema}
        values={values}
        origins={{ sender, isDaily }}
        save={saving}
        isReadOnly={isReadOnly}
        testId="mail"
      >
        {(form) => (
          <>
            <SettingField
              of={form}
              as={TextField}
              name="sender"
              label="Sender"
              help="In every mail."
              testId="sender"
            />
            <SettingField of={form} as={Checkbox} name="isDaily" label="Daily" testId="daily" />
          </>
        )}
      </SettingsForm>
    );
  }
  const section = {
    id: 'mail',
    label: 'Mail',
    permission: 'mail.manage',
    component: lazyPage(() => Promise.resolve({ MailForm }), 'MailForm'),
  };
  const app = testApp({
    features: [tenantSettings([section])],
    fetch: () => Promise.reject(new Error('no call expected')),
    path: '/settings/mail',
    user: { permissions: ['mail.manage'] },
  });
  render(app.element);
  await screen.findByTestId('sender');
  return app;
}

describe('A settings form', () => {
  it('saves after a change; the saved values are the new original ones', async () => {
    const save = vi.fn(() => Promise.resolve());
    await renderForm({ save });
    expect(screen.getByTestId('mail-save')).toBeDisabled();
    await userEvent.type(screen.getByTestId('sender'), ' BE ');
    await userEvent.click(screen.getByTestId('mail-save'));
    expect(save).toHaveBeenCalledExactlyOnceWith({
      sender: 'Shop BE',
      isDaily: true,
      note: 'Kept',
    });
    await waitFor(() => {
      expect(screen.getByTestId('sender')).toHaveValue('Shop BE');
      expect(screen.getByTestId('mail-save')).toBeDisabled();
    });
  });

  it('shows a failed save and keeps what the admin typed', async () => {
    await renderForm({ save: () => Promise.reject(new Error('down')) });
    await userEvent.type(screen.getByTestId('sender'), ' BE');
    await userEvent.click(screen.getByTestId('mail-save'));
    expect(await screen.findByTestId('mail-problem')).toBeInTheDocument();
    expect(screen.getByTestId('sender')).toHaveValue('Shop BE');
  });

  it('goes back to the default of every setting with an origin, and keeps the other values', async () => {
    const save = vi.fn(() => Promise.resolve());
    await renderForm({ sender: byTenant, save });
    await userEvent.click(screen.getByTestId('mail-default'));
    expect(save).toHaveBeenCalledExactlyOnceWith({ sender: null, isDaily: null, note: 'Kept' });
    await waitFor(() => {
      expect(screen.getByTestId('sender')).toHaveValue('Default');
    });
  });

  it('offers the default only when this level set a value', async () => {
    await renderForm();
    expect(screen.queryByTestId('mail-default')).not.toBeInTheDocument();
  });

  it('has no buttons when every setting is locked, and the fields cannot be changed', async () => {
    await renderForm({ sender: locked, isDaily: locked });
    expect(screen.getByTestId('sender')).toHaveAttribute('readonly');
    expect(screen.getByTestId('sender')).toBeEnabled();
    expect(screen.getByTestId('daily')).toBeDisabled();
    expect(screen.queryByTestId('mail-save')).not.toBeInTheDocument();
    expect(screen.queryByTestId('mail-default')).not.toBeInTheDocument();
  });

  it('can still save when one of the settings is not locked', async () => {
    await renderForm({ sender: locked });
    expect(screen.getByTestId('mail-save')).toBeInTheDocument();
    expect(screen.getByTestId('daily')).toBeEnabled();
  });

  it('has no buttons for a user who may only look', async () => {
    await renderForm({ sender: byTenant, isReadOnly: true });
    expect(screen.queryByTestId('mail-save')).not.toBeInTheDocument();
    expect(screen.queryByTestId('mail-default')).not.toBeInTheDocument();
  });

  it('asks before leaving with unsaved changes', async () => {
    const { router } = await renderForm();
    await userEvent.type(screen.getByTestId('sender'), ' BE');
    act(() => {
      void router.navigate({ to: '/' });
    });
    expect(await screen.findByTestId('unsaved-changes')).toBeInTheDocument();
    expect(screen.getByTestId('sender')).toHaveValue('Shop BE');
  });
});

describe('The type of a setting field', () => {
  it('refuses a field whose origin the form does not know', () => {
    expect(fields).toBeTypeOf('function');
  });
});

// Compiled only: `pnpm typecheck` fails when this is accepted.
const fields = (form: SettingsFormApi<Values, 'sender' | 'isDaily'>) => (
  // @ts-expect-error -- `note` has no origin
  <SettingField of={form} as={TextField} name="note" label="Note" />
);
