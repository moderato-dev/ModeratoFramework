import { DescriptionList } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('DescriptionList', () => {
  it('a description list pairs terms and descriptions', () => {
    renderUi(<DescriptionList items={[{ term: 'IBAN', description: 'BE68' }]} />);
    expect(screen.getByRole('term')).toHaveTextContent('IBAN');
    expect(screen.getByRole('definition')).toHaveTextContent('BE68');
  });
});
