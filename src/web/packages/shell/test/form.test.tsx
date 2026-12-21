import { ApiProblem } from '@moderato-dev/api';
import {
  Button,
  ErrorSummary,
  Form,
  TextField,
  UiProvider,
  type UiComponents,
} from '@moderato-dev/ui-contracts';
import { useForm } from '@tanstack/react-form';
import { useState } from 'react';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { z } from 'zod/mini';
import {
  applyServerErrors,
  bindField,
  canSave,
  errorSummaryOf,
  fieldConstraints,
  schemaValidation,
} from '../src/form.js';
import { testComponents } from './ui.js';

type Save = (values: { name: string; iban: string }) => Promise<void>;

const nameMaxLength = 64;
const ibanPattern = /^BE\d{2}/;
// Messages come from the feature's `t` in an app; plain text keeps the test short.
const renameSchema = z.object({
  name: z
    .string()
    .check(z.trim(), z.minLength(1, 'Enter a name.'), z.maxLength(nameMaxLength, 'Too long.')),
  iban: z.string().check(z.regex(ibanPattern, 'Enter a Belgian IBAN.')),
});

function useRenameForm(save: Save, onUnmatched: (messages: string[]) => void) {
  return useForm({
    defaultValues: { name: 'Daily', iban: 'BE68' },
    ...schemaValidation(renameSchema),
    onSubmit: async ({ value, formApi }) => {
      try {
        await save(value);
      } catch (error) {
        onUnmatched(applyServerErrors(formApi, error));
      }
    },
  });
}

function RenameForm({ save }: { save: Save }) {
  const [general, setGeneral] = useState<string[]>([]);
  const form = useRenameForm(save, setGeneral);
  return (
    <form.Subscribe selector={(s) => s}>
      {() => (
        <Form
          aria-label="Rename"
          onSubmit={() => void form.handleSubmit()}
          summary={
            <ErrorSummary
              title="There is a problem"
              errors={errorSummaryOf(form)}
              focusOnChange={false}
            />
          }
        >
          <form.Field name="name">
            {(field) => (
              <TextField
                label="Name"
                {...fieldConstraints(renameSchema.shape.name)}
                {...bindField<string>(field)}
              />
            )}
          </form.Field>
          <form.Field name="iban">
            {(field) => <TextField label="IBAN" {...bindField<string>(field)} />}
          </form.Field>
          {general.map((message) => (
            <p key={message}>{message}</p>
          ))}
          <Button type="submit" isDisabled={!canSave(form)}>
            Save
          </Button>
        </Form>
      )}
    </form.Subscribe>
  );
}

const renderForm = (save: Save = vi.fn(() => Promise.resolve())) =>
  render(
    <UiProvider components={testComponents as UiComponents} navigate={vi.fn()}>
      <RenameForm save={save} />
    </UiProvider>,
  );

describe('Form helpers', () => {
  it('keep Save disabled while the form equals its original values', async () => {
    renderForm();
    const save = screen.getByRole('button', { name: 'Save' });
    expect(save).toBeDisabled();
    await userEvent.type(screen.getByLabelText('Name'), 'x');
    expect(save).toBeEnabled();
    await userEvent.type(screen.getByLabelText('Name'), '{Backspace}');
    expect(save).toBeDisabled();
  });

  it('take isRequired and maxLength from the field schema', () => {
    renderForm();
    expect(screen.getByLabelText('Name')).toBeRequired();
    expect(screen.getByLabelText('Name')).toHaveAttribute('maxlength', String(nameMaxLength));
    expect(screen.getByLabelText('IBAN')).not.toBeRequired();
  });

  it('show a schema error once the field is left', async () => {
    renderForm();
    await userEvent.clear(screen.getByLabelText('Name'));
    expect(screen.queryByText('Enter a name.')).not.toBeInTheDocument();
    await userEvent.tab();
    expect(screen.getAllByText('Enter a name.').length).toBeGreaterThan(0);
  });

  it('map a 400 onto its fields and the summary, until the field is edited', async () => {
    const save = vi.fn(() => {
      return Promise.reject(
        ApiProblem.from(400, {
          status: 400,
          title: 'Invalid',
          errors: { Iban: ['The IBAN is not valid.'], General: ['Try later.'] },
        }),
      );
    });
    renderForm(save);
    await userEvent.type(screen.getByLabelText('IBAN'), '9');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));
    expect(await screen.findByRole('link', { name: 'The IBAN is not valid.' })).toBeInTheDocument();
    expect(screen.getByLabelText('IBAN')).toHaveAttribute('aria-invalid', 'true');
    await userEvent.type(screen.getByLabelText('IBAN'), '0');
    expect(screen.getByLabelText('IBAN')).not.toHaveAttribute('aria-invalid');
  });

  it('return the server messages that match no field on screen', async () => {
    const save = vi.fn(() =>
      Promise.reject(
        ApiProblem.from(400, {
          status: 400,
          title: 'Invalid',
          errors: { General: ['Try later.'] },
        }),
      ),
    );
    renderForm(save);
    await userEvent.type(screen.getByLabelText('IBAN'), '9');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));
    expect(await screen.findByText('Try later.')).toBeInTheDocument();
  });
});
