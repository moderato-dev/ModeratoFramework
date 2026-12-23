import { Popover } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('Popover', () => {
  it('uses the native popover API, without JavaScript positioning', () => {
    renderUi(<Popover trigger="Help">Explanation</Popover>);
    const trigger = screen.getByRole('button', { name: 'Help' });
    const target = trigger.getAttribute('popovertarget');
    expect(target).toBeTruthy();
    expect(document.getElementById(target ?? '')).toHaveAttribute('popover', 'auto');
  });
});
