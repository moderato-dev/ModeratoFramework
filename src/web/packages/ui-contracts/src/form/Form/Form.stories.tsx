import { Button, ErrorSummary, Form, Stack, TextField } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';

const meta = { title: 'Form/Form' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

function RenameForm({ initialErrors }: { initialErrors: Record<string, string> }) {
  const [name, setName] = useState('');
  const [iban, setIban] = useState('');
  const [errors, setErrors] = useState(initialErrors);
  const validate = () => {
    const next: Record<string, string> = {};
    if (!name) {
      next['name'] = 'Enter an account name.';
    }
    if (!iban) {
      next['iban'] = 'Enter an IBAN.';
    }
    setErrors(next);
  };
  return (
    <Form
      aria-label="Open account"
      onSubmit={validate}
      summary={
        <ErrorSummary
          title="There is a problem"
          errors={Object.entries(errors).map(([n, message]) => ({ name: n, message }))}
          focusOnChange={false}
        />
      }
    >
      <TextField
        name="name"
        label="Account name"
        value={name}
        onChange={setName}
        isRequired
        error={errors['name']}
      />
      <TextField
        name="iban"
        label="IBAN"
        value={iban}
        onChange={setIban}
        isRequired
        error={errors['iban']}
      />
      <Stack direction="row">
        <Button type="submit" variant="primary">
          Open account
        </Button>
      </Stack>
    </Form>
  );
}

export const Empty: Story = { render: () => <RenameForm initialErrors={{}} /> };
export const WithErrors: Story = {
  render: () => (
    <RenameForm initialErrors={{ name: 'Enter an account name.', iban: 'Enter an IBAN.' }} />
  ),
};
