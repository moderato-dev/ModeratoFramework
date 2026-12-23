import { Button, Form, TextField, UiProvider, type UiComponents } from '@moderato-dev/ui-contracts';
import { useForm } from '@tanstack/react-form';
import { render, screen, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { z } from 'zod/mini';
import { bindField, FormErrorSummary, schemaValidation } from '../src/index.js';
import { testComponents } from './ui.js';

const hallSchema = z.object({
  name: z.string().check(z.minLength(1, 'Enter a name.')),
  zone: z.string().check(z.minLength(1, 'Enter a zone.')),
});

function HallForm() {
  const form = useForm({
    defaultValues: { name: '', zone: '' },
    ...schemaValidation(hallSchema),
  });
  return (
    <Form
      aria-label="Hall"
      onSubmit={() => void form.handleSubmit()}
      summary={<FormErrorSummary form={form} title="There is a problem" />}
    >
      <form.Field name="name">
        {(field) => <TextField label="Name" {...bindField<string>(field)} />}
      </form.Field>
      <form.Field name="zone">
        {(field) => <TextField label="Zone" {...bindField<string>(field)} />}
      </form.Field>
      <Button type="submit">Save</Button>
    </Form>
  );
}

const renderForm = () => {
  render(
    <UiProvider components={testComponents as UiComponents} navigate={vi.fn()}>
      <HallForm />
    </UiProvider>,
  );
};
const submit = () => userEvent.click(screen.getByRole('button', { name: 'Save' }));
const listed = () =>
  within(screen.getByTestId('error-summary'))
    .getAllByRole('link')
    .map((link) => link.textContent);

describe('The error summary of a form', () => {
  it('lists every wrong field after the first submit of an untouched form', async () => {
    renderForm();
    await submit();
    expect(await screen.findByTestId('error-summary')).toBeInTheDocument();
    expect(listed()).toEqual(['Enter a name.', 'Enter a zone.']);
  });

  it('lists every wrong field when the submit comes from a field left with an error', async () => {
    renderForm();
    await userEvent.click(screen.getByLabelText('Name'));
    await submit();
    expect(await screen.findByTestId('error-summary')).toBeInTheDocument();
    expect(listed()).toEqual(['Enter a name.', 'Enter a zone.']);
  });

  it('stays away until a submit, however many fields were left with an error', async () => {
    renderForm();
    await userEvent.click(screen.getByLabelText('Name'));
    await userEvent.tab();
    expect(await screen.findByText('Enter a name.')).toBeInTheDocument();
    expect(screen.queryByTestId('error-summary')).not.toBeInTheDocument();
  });

  it('changes on a submit only, so typing never loses the focus to it', async () => {
    renderForm();
    await submit();
    await screen.findByTestId('error-summary');
    await userEvent.type(screen.getByLabelText('Name'), 'Studio');
    expect(listed()).toEqual(['Enter a name.', 'Enter a zone.']);
    await submit();
    await vi.waitFor(() => {
      expect(listed()).toEqual(['Enter a zone.']);
    });
    await userEvent.type(screen.getByLabelText('Zone'), 'Floor');
    await submit();
    await vi.waitFor(() => {
      expect(screen.queryByTestId('error-summary')).not.toBeInTheDocument();
    });
  });
});
