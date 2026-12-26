import { Checkbox, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { Controlled } from '../../story-helpers.js';

const meta = { title: 'Fields/Checkbox' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

export const CheckboxStates: Story = {
  render: () => (
    <Stack gap="lg">
      <Controlled initial={false}>
        {(v, set) => (
          <Checkbox name="terms" label="I accept the terms" isSelected={v} onChange={set} />
        )}
      </Controlled>
      <Controlled initial={false}>
        {(v, set) => (
          <Checkbox
            name="terms-invalid"
            label="I accept the terms"
            isSelected={v}
            onChange={set}
            isRequired
            error="Accept the terms to continue."
          />
        )}
      </Controlled>
      <Checkbox
        name="mixed"
        label="Some accounts"
        isSelected={false}
        isIndeterminate
        onChange={() => undefined}
      />
      <Checkbox name="disabled" label="Disabled" isSelected onChange={() => undefined} isDisabled />
    </Stack>
  ),
};

export const CheckboxGroup: Story = {
  render: () => (
    <Controlled<string[]> initial={['editor']}>
      {(roles, set) => (
        <Stack gap="sm">
          {['Reader', 'Editor', 'Administrator'].map((label) => {
            const role = label.toLowerCase();
            return (
              <Checkbox
                key={role}
                name="roles"
                label={label}
                isSelected={roles.includes(role)}
                onChange={(isSelected) => {
                  set(isSelected ? [...roles, role] : roles.filter((item) => item !== role));
                }}
              />
            );
          })}
        </Stack>
      )}
    </Controlled>
  ),
};
