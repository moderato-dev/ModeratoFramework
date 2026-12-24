import { ErrorSummary, Form, TextField } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Form/ErrorSummary' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const Errors: Story = {
  render: () => (
    <Form
      aria-label="Rename account"
      onSubmit={() => undefined}
      summary={
        <ErrorSummary
          title="Correct 1 field"
          errors={[{ name: 'name', message: 'Enter an account name.' }]}
        />
      }
    >
      <TextField
        name="name"
        label="Account name"
        value=""
        onChange={() => undefined}
        error="Enter an account name."
      />
    </Form>
  ),
};
