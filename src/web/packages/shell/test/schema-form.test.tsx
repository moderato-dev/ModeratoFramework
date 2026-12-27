import { ApiProblem } from '@moderato-dev/api';
import { createI18n, I18nProvider } from '@moderato-dev/i18n';
import { Button, Checkbox, NumberField, TextField } from '@moderato-dev/ui-contracts/components';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { z } from 'zod/mini';
import {
  createShellQueryClient,
  FormField,
  parseRuntimeConfig,
  SchemaForm,
  ShellProvider,
  useSchemaForm,
  type SchemaFormApi,
} from '../src/index.js';

const nameMaxLength = 64;
const schema = z.object({
  name: z.string().check(z.trim(), z.minLength(1, 'Enter a name.'), z.maxLength(nameMaxLength)),
  note: z.string(),
  seats: z.number('Enter a number.'),
  isOpen: z.boolean(),
  zones: z.array(z.object({ name: z.string().check(z.minLength(1, 'Name the zone.')) })),
});

const defaultValues = {
  name: '',
  note: '',
  seats: null as number | null,
  isOpen: false,
  zones: [{ name: 'Stalls' }],
};

interface Props {
  save?: (values: z.output<typeof schema>) => void;
  error?: unknown;
  problemsTitle?: string;
}

function HallForm({ save = vi.fn(), error = null, problemsTitle = 'Check the hall' }: Props) {
  const form = useSchemaForm({ schema, defaultValues, error, onSubmit: save });
  return (
    <SchemaForm of={form} title="Hall" problemsTitle={problemsTitle} testId="hall">
      <FormField of={form} as={TextField} name="name" label="Name" testId="name" />
      <FormField of={form} as={TextField} name="note" label="Note" testId="note" />
      <FormField of={form} as={NumberField} name="seats" label="Seats" testId="seats" />
      <FormField of={form} as={Checkbox} name="isOpen" label="Open" testId="open" />
      <FormField of={form} as={TextField} name="zones[0].name" label="Zone" testId="zone" />
      <Button type="submit" testId="save">
        Save
      </Button>
    </SchemaForm>
  );
}

async function renderForm(props: Props = {}) {
  const i18n = await createI18n({ language: 'en', namespaces: [] });
  render(
    <I18nProvider i18n={i18n}>
      <ShellProvider
        config={parseRuntimeConfig({})}
        queryClient={createShellQueryClient()}
        auth={false}
        navigate={vi.fn()}
      >
        <HallForm {...props} />
      </ShellProvider>
    </I18nProvider>,
  );
}

describe('A schema form', () => {
  it('gives the save the values as the schema returns them', async () => {
    const save = vi.fn();
    await renderForm({ save });
    await userEvent.type(screen.getByTestId('name'), ' Main hall ');
    await userEvent.type(screen.getByTestId('seats'), '5');
    await userEvent.click(screen.getByTestId('open'));
    await userEvent.click(screen.getByTestId('save'));
    expect(save).toHaveBeenCalledExactlyOnceWith({
      name: 'Main hall',
      note: '',
      seats: 5,
      isOpen: true,
      zones: [{ name: 'Stalls' }],
    });
  });

  it('takes the required mark and the maximum length of a field from the schema', async () => {
    await renderForm();
    expect(screen.getByTestId('name')).toBeRequired();
    expect(screen.getByTestId('name')).toHaveAttribute('maxlength', String(nameMaxLength));
    expect(screen.getByTestId('zone')).toBeRequired();
    expect(screen.getByTestId('note')).not.toBeRequired();
  });

  it('refuses wrong values: the message stands at the field and in the list', async () => {
    const save = vi.fn();
    await renderForm({ save });
    await userEvent.click(screen.getByTestId('save'));
    expect(save).not.toHaveBeenCalled();
    expect(screen.getByTestId('error-summary')).toHaveTextContent('Enter a name.');
    expect(screen.getAllByText('Enter a name.')).toHaveLength(2);
  });

  it('shows a failed save above the form and at the field the server names', async () => {
    const detail = 'This name is taken.';
    const error = ApiProblem.from(409, {
      status: 409,
      detail,
      fieldErrors: [{ field: 'name', messageKey: 'hall.taken', parameters: {}, detail }],
    });
    await renderForm({ error });
    expect(screen.getByTestId('hall-problem')).toHaveTextContent(detail);
    expect(screen.getAllByText(detail)).toHaveLength(2);
  });
});

describe('The type of a form field', () => {
  it('refuses an unknown name, a component of another value and a missing label', () => {
    expect(fields).toBeTypeOf('function');
  });
});

// Compiled only: `pnpm typecheck` fails when one of these is accepted.
const fields = (form: SchemaFormApi<typeof defaultValues>) => [
  // @ts-expect-error -- no field `nam`
  <FormField key="1" of={form} as={TextField} name="nam" label="Name" />,
  // @ts-expect-error -- `seats` is a number
  <FormField key="2" of={form} as={TextField} name="seats" label="Seats" />,
  // @ts-expect-error -- `name` is no yes or no
  <FormField key="3" of={form} as={Checkbox} name="name" label="Name" />,
  // @ts-expect-error -- a field has a label
  <FormField key="4" of={form} as={TextField} name="name" />,
];
