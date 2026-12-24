import { Badge } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('Badge', () => {
  it('a badge shows its text', () => {
    renderUi(<Badge tone="success">open</Badge>);
    expect(screen.getByText('open')).toBeInTheDocument();
  });
});
