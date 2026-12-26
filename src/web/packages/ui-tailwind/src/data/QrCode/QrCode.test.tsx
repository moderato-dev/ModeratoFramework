import { QrCode } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../../testing/render.js';

const squaresOf = (testId: string) =>
  screen.getByTestId(testId).querySelector('path')?.getAttribute('d');

describe('QrCode', () => {
  it('is an image with a name', () => {
    renderUi(<QrCode label="Scan to set up" value="otpauth://totp/Shop:ada?secret=ABC" />);
    expect(screen.getByRole('img', { name: 'Scan to set up' })).toBeInTheDocument();
  });

  it('draws another code for another value', () => {
    renderUi(
      <>
        <QrCode testId="one" label="one" value="https://example.com/1" />
        <QrCode testId="two" label="two" value="https://example.com/2" />
      </>,
    );
    expect(squaresOf('one')).not.toBe(squaresOf('two'));
  });
});
