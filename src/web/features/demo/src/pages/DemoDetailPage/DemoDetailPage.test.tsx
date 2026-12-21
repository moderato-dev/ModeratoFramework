import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderAt } from '../../../test/app.js';

describe('Demo', () => {
  it('opens the details of an item', async () => {
    render((await renderAt('/demo')).element);
    await userEvent.click(await screen.findByRole('link', { name: 'Ada' }));
    expect(await screen.findByRole('heading', { level: 1, name: 'Ada' })).toBeInTheDocument();
  });
});
