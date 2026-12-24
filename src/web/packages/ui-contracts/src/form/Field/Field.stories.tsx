import { Field } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Form/Field' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const CustomField: Story = {
  render: () => (
    <Field
      name="colour"
      label="Card colour"
      description="A custom control gets the label and error wiring."
      error="Pick a colour."
    >
      {(control) => <input type="color" defaultValue="#1d4ed8" {...control} />}
    </Field>
  ),
};
