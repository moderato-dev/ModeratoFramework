import { UiProvider } from '@moderato-dev/ui-contracts';
import { Button, ErrorSummary, Form, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { fireEvent, render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { z } from 'zod/mini';
import {
  bindField,
  canSave,
  errorSummaryOf,
  fieldConstraints,
  schemaValidation,
} from '../src/form.js';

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

function RenameForm({ save }: { save: Save }) {
  const form = useForm({
    defaultValues: { name: 'Daily', iban: 'BE68' },
    ...schemaValidation(renameSchema),
    onSubmit: ({ value }) => save(value),
  });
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
    <UiProvider navigate={vi.fn()}>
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

  it('show the error of a field left by a press after the release, so nothing moves under it', async () => {
    renderForm();
    const user = userEvent.setup();
    await user.clear(screen.getByLabelText('Name'));
    await user.pointer({ keys: '[MouseLeft>]', target: screen.getByLabelText('IBAN') });
    expect(screen.getByLabelText('IBAN')).toHaveFocus();
    expect(screen.queryByText('Enter a name.')).not.toBeInTheDocument();
    await user.pointer('[/MouseLeft]');
    expect(screen.getAllByText('Enter a name.').length).toBeGreaterThan(0);
  });

  it('show the error also when the press ends without a click', async () => {
    renderForm();
    const user = userEvent.setup();
    await user.clear(screen.getByLabelText('Name'));
    await user.pointer({ keys: '[MouseLeft>]', target: screen.getByLabelText('IBAN') });
    fireEvent.pointerCancel(document.body);
    expect((await screen.findAllByText('Enter a name.')).length).toBeGreaterThan(0);
  });
});
