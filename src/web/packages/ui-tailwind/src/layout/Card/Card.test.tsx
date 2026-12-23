import { Card } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('Card', () => {
  it('a titled card is a region named by its heading', () => {
    renderUi(
      <Card title="Balance" headingLevel={3}>
        € 10
      </Card>,
    );
    expect(screen.getByRole('region', { name: 'Balance' })).toContainElement(
      screen.getByRole('heading', { level: 3 }),
    );
  });
});
