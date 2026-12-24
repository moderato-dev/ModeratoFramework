import { ToggleButton, ToggleButtonGroup } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { Controlled } from '../../story-helpers.js';

const meta = { title: 'Actions/ToggleButtonGroup' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const seats = ['A1', 'A2', 'A3', 'A4', 'A5', 'A6'];

export const SeveralPressed: Story = {
  render: () => (
    <Controlled<readonly string[]> initial={['A2', 'A3']}>
      {(chosen, set) => (
        <ToggleButtonGroup aria-label="Row A">
          {seats.map((seat) => (
            <ToggleButton
              key={seat}
              size="sm"
              isSelected={chosen.includes(seat)}
              isDisabled={seat === 'A5'}
              onChange={(isSelected) => {
                set(isSelected ? [...chosen, seat] : chosen.filter((s) => s !== seat));
              }}
            >
              {seat === 'A5' ? 'A5 (sold)' : seat}
            </ToggleButton>
          ))}
        </ToggleButtonGroup>
      )}
    </Controlled>
  ),
};

export const OnePressed: Story = {
  render: () => (
    <Controlled initial="Week">
      {(view, set) => (
        <ToggleButtonGroup aria-label="Period">
          {['Day', 'Week', 'Month'].map((period) => (
            <ToggleButton
              key={period}
              isSelected={period === view}
              onChange={() => {
                set(period);
              }}
            >
              {period}
            </ToggleButton>
          ))}
        </ToggleButtonGroup>
      )}
    </Controlled>
  ),
};
