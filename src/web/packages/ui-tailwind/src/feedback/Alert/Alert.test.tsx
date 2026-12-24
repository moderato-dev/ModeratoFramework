import { Alert } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('Alert', () => {
  it('a static alert is not a live region', () => {
    renderUi(
      <Alert tone="danger" live="off">
        Notice
      </Alert>,
    );
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });
});
