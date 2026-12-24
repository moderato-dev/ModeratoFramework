import { Alert, Progress } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('Progress', () => {
  it('progress is a labelled native progress bar', () => {
    renderUi(<Progress label="Upload" value={40} />);
    expect(screen.getByRole('progressbar', { name: 'Upload' })).toHaveAttribute('value', '40');
  });

  it.each([
    ['danger', 'alert'],
    ['warning', 'alert'],
    ['success', 'status'],
    ['info', 'status'],
  ] as const)('a %s alert has role %s', (tone, role) => {
    renderUi(<Alert tone={tone}>Message</Alert>);
    expect(screen.getByRole(role)).toHaveTextContent('Message');
  });
});
