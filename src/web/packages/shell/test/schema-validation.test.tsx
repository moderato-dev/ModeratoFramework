import { Form, TextField, UiProvider, type UiComponents } from '@moderato-dev/ui-contracts';
import { useForm } from '@tanstack/react-form';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { z } from 'zod/mini';
import { bindField, schemaValidation, type SchemaValidationOptions } from '../src/form.js';
import { testComponents } from './ui.js';

const zoneSchema = z.object({
  name: z.string().check(z.minLength(1, 'Enter a name.')),
  zone: z.string().check(z.minLength(1, 'Enter a zone.')),
});

function ZoneForm({ onSubmit }: { onSubmit: () => void }) {
  const form = useForm({
    defaultValues: { name: '', zone: '' },
    ...schemaValidation(zoneSchema),
    onSubmit,
  });
  return (
    <Form aria-label="Create a zone" onSubmit={() => void form.handleSubmit()}>
      <form.Field name="name">
        {(field) => <TextField label="Name" {...bindField<string>(field)} />}
      </form.Field>
      <form.Field name="zone">
        {(field) => <TextField label="Zone" {...bindField<string>(field)} />}
      </form.Field>
      <button type="submit">Create</button>
    </Form>
  );
}

const codeSchema = z.object({ code: z.string().check(z.minLength(1, 'Enter a code.')) });

function CodeForm({ options }: { options?: SchemaValidationOptions }) {
  const form = useForm({
    defaultValues: { code: '' },
    ...schemaValidation(codeSchema, options),
  });
  return (
    <Form aria-label="Apply a code" onSubmit={() => void form.handleSubmit()}>
      <form.Field name="code">
        {(field) => <TextField label="Code" {...bindField<string>(field)} />}
      </form.Field>
      <button type="submit">Apply</button>
    </Form>
  );
}

const renderForm = (options?: SchemaValidationOptions) =>
  render(
    <UiProvider components={testComponents as UiComponents} navigate={vi.fn()}>
      <CodeForm options={options} />
    </UiProvider>,
  );

describe('schemaValidation', () => {
  it('check a field when it is left, and again when it is left the next time', async () => {
    renderForm();
    await userEvent.click(screen.getByLabelText('Code'));
    await userEvent.tab();
    expect(screen.getByText('Enter a code.')).toBeInTheDocument();
    await userEvent.type(screen.getByLabelText('Code'), 'A');
    expect(screen.getByText('Enter a code.')).toBeInTheDocument();
    await userEvent.tab();
    expect(screen.queryByText('Enter a code.')).not.toBeInTheDocument();
  });

  it('check on every change after a submit attempt', async () => {
    renderForm();
    await userEvent.click(screen.getByRole('button', { name: 'Apply' }));
    expect(await screen.findByText('Enter a code.')).toBeInTheDocument();
    await userEvent.type(screen.getByLabelText('Code'), 'A');
    expect(screen.queryByText('Enter a code.')).not.toBeInTheDocument();
  });

  it('in submit mode, leave an optional-looking field alone until the submit', async () => {
    renderForm({ mode: 'submit' });
    await userEvent.click(screen.getByLabelText('Code'));
    await userEvent.tab();
    expect(screen.queryByText('Enter a code.')).not.toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'Apply' }));
    expect(await screen.findByText('Enter a code.')).toBeInTheDocument();
  });

  it('submit what was filled in on Enter, though leaving an earlier field found the last one empty', async () => {
    const onSubmit = vi.fn();
    render(
      <UiProvider components={testComponents as UiComponents} navigate={vi.fn()}>
        <ZoneForm onSubmit={onSubmit} />
      </UiProvider>,
    );
    await userEvent.type(screen.getByLabelText('Name'), 'Hall');
    await userEvent.type(screen.getByLabelText('Zone'), 'Floor{Enter}');
    await vi.waitFor(() => {
      expect(onSubmit).toHaveBeenCalledOnce();
    });
    expect(screen.getByLabelText('Zone')).toHaveFocus();
    expect(screen.queryByText('Enter a zone.')).not.toBeInTheDocument();
  });

  it('refuse a wrong value on Enter and show it', async () => {
    const onSubmit = vi.fn();
    render(
      <UiProvider components={testComponents as UiComponents} navigate={vi.fn()}>
        <ZoneForm onSubmit={onSubmit} />
      </UiProvider>,
    );
    await userEvent.type(screen.getByLabelText('Name'), 'Hall{Enter}');
    expect(await screen.findByText('Enter a zone.')).toBeInTheDocument();
    expect(onSubmit).not.toHaveBeenCalled();
  });
});
