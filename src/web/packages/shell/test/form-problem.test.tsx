import { ApiProblem, useApiMutation } from '@moderato-dev/api';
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
  type TelemetryEvent,
} from '../src/index.js';

type Save = (values: { name: string }) => Promise<void>;

function RenameForm({ save, isReasonAtField }: { save: Save; isReasonAtField: boolean }) {
  const rename = useApiMutation((values: { name: string }) => save(values));
  const serverErrors = useFieldErrors(rename.error);
  const form = useForm({
    defaultValues: { name: 'Daily' },
    onSubmit: ({ value }) => {
      rename.mutate({ ...value });
    },
  });
  return (
    <Form
      aria-label="Rename"
      onSubmit={() => void form.handleSubmit()}
      summary={<FormProblem error={rename.error} />}
    >
      <form.Field name="name">
        {(field) => (
          <TextField
            label="Name"
            {...bindField<string>(field, isReasonAtField ? serverErrors : undefined)}
          />
        )}
      </form.Field>
      <Button type="submit">Save</Button>
    </Form>
  );
}

function renderForm(save: Save, isReasonAtField = false) {
  const telemetry = vi.fn<(event: TelemetryEvent) => void>();
  render(
    <ShellProvider
      config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
      auth={false}
      queryClient={createShellQueryClient()}
      navigate={vi.fn()}
      telemetry={telemetry}
    >
      <RenameForm save={save} isReasonAtField={isReasonAtField} />
    </ShellProvider>,
  );
  return { telemetry };
}

describe('A form whose save fails', () => {
  it('shows a business problem above the form as one message', async () => {
    const save = vi.fn(() =>
      Promise.reject(new ApiProblem(409, { status: 409, detail: 'The name is taken.' })),
    );
    renderForm(save);
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('The name is taken.');
    expect(screen.getByRole('alert')).toHaveAttribute('data-comes-into-view', 'true');
    expect(screen.getByLabelText('Name')).not.toHaveAttribute('aria-invalid');
  });

  it('shows an uncaught validation problem as the generic message and logs its field names', async () => {
    const save = vi.fn(() =>
      Promise.reject(
        ApiProblem.from(400, {
          status: 400,
          title: 'One or more validation errors occurred.',
          traceId: 't-1',
          errors: { Name: ['secret value is too long'] },
        }),
      ),
    );
    const { telemetry } = renderForm(save);
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Some of the data was not accepted.');
    expect(alert).not.toHaveTextContent('secret');
    expect(screen.getByLabelText('Name')).not.toHaveAttribute('aria-invalid');
    expect(telemetry).toHaveBeenCalledWith(
      expect.objectContaining({ kind: 'validation-mismatch', fields: ['name'], traceId: 't-1' }),
    );
  });

  it('shows the reason at a field that takes it from the server, until the next save', async () => {
    const save = vi
      .fn<Save>()
      .mockRejectedValueOnce(ApiProblem.from(400, { status: 400, errors: { Name: ['Not now.'] } }))
      .mockResolvedValueOnce(undefined);
    renderForm(save, true);
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));
    await vi.waitFor(() => {
      expect(screen.getByText('Not now.')).toBeInTheDocument();
    });
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));
    await vi.waitFor(() => {
      expect(screen.queryByText('Not now.')).not.toBeInTheDocument();
    });
  });

  it('logs no mismatch for a business problem', async () => {
    const save = vi.fn(() => Promise.reject(new ApiProblem(409, { detail: 'Taken.' })));
    const { telemetry } = renderForm(save);
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));
    await screen.findByRole('alert');
    expect(telemetry).not.toHaveBeenCalledWith(
      expect.objectContaining({ kind: 'validation-mismatch' }),
    );
  });

  it('clears the message when the form is saved again', async () => {
    const save = vi
      .fn<Save>()
      .mockRejectedValueOnce(new ApiProblem(409, { detail: 'Taken.' }))
      .mockResolvedValueOnce(undefined);
    renderForm(save);
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));
    await screen.findByRole('alert');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));
    await vi.waitFor(() => {
      expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    });
  });

  it('names a concurrency conflict as changed meanwhile', async () => {
    const save = vi.fn(() =>
      Promise.reject(
        new ApiProblem(412, { detail: 'Precondition failed', code: 'concurrency.stale-version' }),
      ),
    );
    renderForm(save);
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('changed since you opened it');
  });
});
