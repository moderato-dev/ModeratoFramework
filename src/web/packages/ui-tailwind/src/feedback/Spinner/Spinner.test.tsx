import { Spinner } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('Spinner', () => {
  it('a spinner is a polite status with its label', () => {
    renderUi(<Spinner label="Loading accounts" />);
    expect(screen.getByRole('status')).toHaveTextContent('Loading accounts');
  });
});
