import { Stack, ToggleButton } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { userEvent } from 'storybook/test';
import { Controlled } from '../../story-helpers.js';

const meta = { title: 'Actions/ToggleButton' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const states = () => (
  <Stack direction="row" align="center">
    <Controlled initial={false}>
      {(v, set) => (
        <ToggleButton isSelected={v} onChange={set}>
          Not pressed
        </ToggleButton>
      )}
    </Controlled>
    <Controlled initial={true}>
      {(v, set) => (
        <ToggleButton isSelected={v} onChange={set}>
          Pressed
        </ToggleButton>
      )}
    </Controlled>
    <Controlled initial={true}>
      {(v, set) => (
        <ToggleButton size="sm" isSelected={v} onChange={set}>
          Small
        </ToggleButton>
      )}
    </Controlled>
    <Controlled initial={true}>
      {(v, set) => (
        <ToggleButton aria-label="Favourite" isSelected={v} onChange={set}>
          <span aria-hidden="true">★</span>
        </ToggleButton>
      )}
    </Controlled>
    <ToggleButton isSelected={false} onChange={() => undefined} isDisabled>
      Disabled
    </ToggleButton>
    <ToggleButton isSelected onChange={() => undefined} isDisabled>
      Disabled, pressed
    </ToggleButton>
  </Stack>
);

export const ToggleButtonStates: Story = { render: states };
export const Focused: Story = {
  render: states,
  play: async () => {
    await userEvent.tab();
  },
};
