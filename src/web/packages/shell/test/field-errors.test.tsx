import { ApiProblem, useApiMutation, type ProblemDetailsBody } from '@moderato-dev/api';
import { createI18n, defineNamespace, I18nProvider } from '@moderato-dev/i18n';
import { Button, Form, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import {
  bindField,
  createShellQueryClient,
  FormProblem,
  parseRuntimeConfig,
  ShellProvider,
  useFieldErrors,
} from '../src/index.js';

const messages = defineNamespace('zones', {
  en: () => ({ 'zones.name-taken': '{name} is taken.' }),
});

type Save = (values: object) => Promise<void>;

function ZonesForm({ save }: { save: Save }) {
  const saving = useApiMutation((values: object) => save(values));
  const serverErrors = useFieldErrors(saving.error);
  const form = useForm({
    defaultValues: { zones: [{ name: 'Stalls' }, { name: 'Balcony' }] },
    onSubmit: () => {
      saving.mutate({});
    },
  });
  return (
    <Form
      aria-label="Zones"
      onSubmit={() => void form.handleSubmit()}
      summary={<FormProblem error={saving.error} testId="problem" />}
    >
      {[0, 1].map((index) => (
        <form.Field key={index} name={`zones[${index}].name`}>
          {(field) => (
            <TextField
              label={`Zone ${String(index)}`}
              testId={`zone-${String(index)}`}
              {...bindField<string>(field, serverErrors)}
            />
          )}
        </form.Field>
      ))}
      <Button type="submit" testId="save">
        Save
      </Button>
    </Form>
  );
}

const refusal = (status: number, body: ProblemDetailsBody) => ApiProblem.from(status, body);

const taken = (...fields: string[]) => {
  const message = {
    messageKey: 'zones.name-taken',
    parameters: { name: 'Balcony' },
    detail: 'Balcony is bezet.',
  };
  return refusal(409, {
    status: 409,
    ...message,
    fieldErrors: fields.map((field) => ({ field, ...message })),
  });
};

async function submit(save: Save) {
  const i18n = await createI18n({ language: 'en', namespaces: [messages] });
  render(
    <I18nProvider i18n={i18n}>
      <ShellProvider
        config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
        auth={false}
        queryClient={createShellQueryClient()}
        navigate={vi.fn()}
        telemetry={vi.fn()}
      >
        <ZonesForm save={save} />
      </ShellProvider>
    </I18nProvider>,
  );
  await userEvent.click(screen.getByTestId('save'));
  await screen.findByTestId('problem');
}

describe('A field the server refuses', () => {
  it('shows the message of its key in the language of the user', async () => {
    await submit(() =>
      Promise.reject(
        refusal(400, {
          status: 400,
          fieldErrors: [
            {
              field: 'Zones[0].Name',
              messageKey: 'zones.name-taken',
              parameters: { name: 'Stalls' },
              detail: 'Stalls is bezet.',
            },
          ],
        }),
      ),
    );
    expect(screen.getByTestId('zone-0')).toHaveAccessibleDescription('Stalls is taken.');
  });

  it('shows the text of the server when the app does not know the key', async () => {
    await submit(() =>
      Promise.reject(
        refusal(400, {
          status: 400,
          fieldErrors: [
            { field: 'Zones[0].Name', messageKey: 'validation.required', detail: 'Verplicht.' },
          ],
        }),
      ),
    );
    expect(screen.getByTestId('zone-0')).toHaveAccessibleDescription('Verplicht.');
  });
});

describe('A business rule about a field', () => {
  it('shows at the row it is about and above the form', async () => {
    await submit(() => Promise.reject(taken('Zones[1].Name')));
    expect(screen.getByTestId('zone-1')).toHaveAccessibleDescription('Balcony is taken.');
    expect(screen.getByTestId('zone-0')).not.toHaveAttribute('aria-invalid');
    expect(screen.getByTestId('problem')).toHaveTextContent('Balcony is taken.');
  });

  it('shows at both fields it names', async () => {
    await submit(() => Promise.reject(taken('Zones[0].Name', 'Zones[1].Name')));
    expect(screen.getByTestId('zone-0')).toHaveAccessibleDescription('Balcony is taken.');
    expect(screen.getByTestId('zone-1')).toHaveAccessibleDescription('Balcony is taken.');
  });

  it('shows above the form when the form does not have the field', async () => {
    await submit(() => Promise.reject(taken('Venue')));
    expect(screen.getByTestId('problem')).toHaveTextContent('Balcony is taken.');
  });

  it('does not stop the next save, which clears it', async () => {
    const save = vi.fn<Save>().mockRejectedValueOnce(taken('Zones[1].Name')).mockResolvedValue();
    await submit(save);
    await userEvent.click(screen.getByTestId('save'));
    await vi.waitFor(() => {
      expect(screen.queryByTestId('problem')).not.toBeInTheDocument();
    });
    expect(save).toHaveBeenCalledTimes(2);
    expect(screen.getByTestId('zone-1')).not.toHaveAttribute('aria-invalid');
  });
});
