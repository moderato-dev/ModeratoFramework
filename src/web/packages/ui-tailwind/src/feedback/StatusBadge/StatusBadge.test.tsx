import type { StatusKind } from '@moderato-dev/ui-contracts';
import { StatusBadge } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../../testing/render.js';

const kinds: StatusKind[] = [
  'draft',
  'waiting',
  'running',
  'active',
  'done',
  'attention',
  'failed',
  'inactive',
];

describe('StatusBadge', () => {
  it('shows the text of the status, with an icon screen readers skip', () => {
    renderUi(
      <StatusBadge kind="done" testId="order-status">
        Paid
      </StatusBadge>,
    );
    const badge = screen.getByTestId('order-status');
    expect(badge).toHaveTextContent('Paid');
    expect(badge.querySelector('svg')).toHaveAttribute('aria-hidden', 'true');
  });

  it.each([
    ['done', 'success'],
    ['attention', 'warning'],
    ['failed', 'danger'],
    ['waiting', 'info'],
    ['inactive', 'neutral'],
  ] as const)('gives %s the colour of %s', (kind, tone) => {
    renderUi(
      <StatusBadge kind={kind} testId="status">
        x
      </StatusBadge>,
    );
    expect(screen.getByTestId('status').className).toContain(`badge--${tone}`);
  });

  it('has a different icon for every kind, so colour is never the only difference', () => {
    renderUi(
      <>
        {kinds.map((kind) => (
          <StatusBadge key={kind} kind={kind} testId={kind}>
            {kind}
          </StatusBadge>
        ))}
      </>,
    );
    const icons = kinds.map((kind) =>
      screen.getByTestId(kind).querySelector('path')?.getAttribute('d'),
    );
    expect(new Set(icons).size).toBe(kinds.length);
  });
});
