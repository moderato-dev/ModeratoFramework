import {
  Button,
  ToggleButton,
  ToggleButtonGroup,
  Tree,
} from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

const seat = (name: string) => screen.getByRole('button', { name });

describe('ToggleButtonGroup', () => {
  beforeEach(() => {
    renderUi(
      <>
        <ToggleButtonGroup aria-label="Row A">
          {['A1', 'A2', 'A3'].map((name) => (
            <ToggleButton
              key={name}
              isSelected={false}
              onChange={vi.fn()}
              isDisabled={name === 'A2'}
            >
              {name}
            </ToggleButton>
          ))}
        </ToggleButtonGroup>
        <Button>Next</Button>
      </>,
    );
  });

  it('is a named toolbar', () => {
    expect(screen.getByRole('toolbar', { name: 'Row A' })).toContainElement(seat('A1'));
  });

  it('is one tab stop; the arrow keys move and skip a disabled button', async () => {
    await userEvent.tab();
    expect(seat('A1')).toHaveFocus();
    await userEvent.keyboard('{ArrowRight}');
    expect(seat('A3')).toHaveFocus();
    await userEvent.tab();
    expect(seat('Next')).toHaveFocus();
    await userEvent.tab({ shift: true });
    expect(seat('A3')).toHaveFocus();
  });

  // React Aria's Shift+Tab focuses the tree by script first.
  it('gets the focus back on the button used last from a tree', async () => {
    renderUi(
      <>
        <ToggleButtonGroup aria-label="Row B">
          {['B1', 'B2', 'B3'].map((name) => (
            <ToggleButton key={name} isSelected={false} onChange={vi.fn()}>
              {name}
            </ToggleButton>
          ))}
        </ToggleButtonGroup>
        <Tree aria-label="Halls" nodes={[{ id: 'studio', label: 'Studio' }]} testId="halls" />
      </>,
    );
    await userEvent.click(seat('B2'));
    await userEvent.tab();
    expect(screen.getByTestId('halls-studio')).toHaveFocus();
    await userEvent.tab({ shift: true });
    expect(seat('B2')).toHaveFocus();
  });

  it('leaves the focus on a clicked button when another one was used last', async () => {
    await userEvent.click(seat('A1'));
    await userEvent.click(seat('Next'));
    await userEvent.click(seat('A3'));
    expect(seat('A3')).toHaveFocus();
  });
});
