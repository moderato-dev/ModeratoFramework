import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { backend, renderAt } from '../../../test/app.js';

describe('The dead letters', () => {
  it('lists the messages and jobs without their content', async () => {
    render((await renderAt('/platform/dead-letters')).element);

    expect(await screen.findByTestId('dead-letter-count')).toHaveTextContent('2 dead letters');
    const row = screen.getByTestId('view-message-1').closest('tr');
    expect(row).toHaveTextContent('payments.payment-succeeded.v1');
    expect(row).toHaveTextContent('Rejected');
    expect(screen.queryByTestId('content-body')).not.toBeInTheDocument();
  });

  it('shows the content only after asking for it', async () => {
    const { fetch, sent } = backend();
    render((await renderAt('/platform/dead-letters', { fetch })).element);

    await userEvent.click(await screen.findByTestId('view-message-1'));

    expect(await screen.findByTestId('content-body')).toHaveTextContent('BE68');
    expect(sent.at(-1)).toEqual({
      url: 'QUERY /api/moderato/platform/dead-letters/content',
      body: { kind: 'Message', id: 'message-1' },
    });
  });

  it('does not read the content again when the window gets focus', async () => {
    const { fetch, sent } = backend();
    render((await renderAt('/platform/dead-letters', { fetch })).element);
    await userEvent.click(await screen.findByTestId('view-message-1'));
    await screen.findByTestId('content-body');
    const reads = () => sent.filter((call) => call.url.includes('/dead-letters/content')).length;
    expect(reads()).toBe(1);

    window.dispatchEvent(new Event('visibilitychange'));
    await new Promise((resolve) => setTimeout(resolve, 100));

    expect(reads()).toBe(1);
  });

  it('says which right is missing instead of offering the content', async () => {
    render(
      (
        await renderAt('/platform/dead-letters', {
          user: { permissions: ['platform.dead-letters.read', 'platform.dead-letters.replay'] },
        })
      ).element,
    );

    expect(await screen.findByTestId('missing-right-message-1')).toHaveTextContent(
      'platform.dead-letters.content',
    );
    expect(screen.queryByTestId('view-message-1')).not.toBeInTheDocument();
    expect(screen.queryByTestId('discard-message-1')).not.toBeInTheDocument();
  });

  it('replays a message after a confirmation', async () => {
    const { fetch, sent } = backend();
    render((await renderAt('/platform/dead-letters', { fetch })).element);

    await userEvent.click(await screen.findByTestId('replay-message-1'));
    await userEvent.click(await screen.findByTestId('confirm-action'));

    await waitFor(() => {
      expect(screen.getByTestId('dead-letter-count')).toHaveTextContent('1 dead letter');
    });
    expect(
      sent.some((call) => call.url === 'POST /api/moderato/platform/dead-letters/replay'),
    ).toBe(true);
  });

  it('filters by kind through the URL', async () => {
    const { element, router } = await renderAt('/platform/dead-letters');
    render(element);

    await userEvent.selectOptions(await screen.findByTestId('dead-letter-kind'), 'Job');

    await waitFor(() => {
      expect(router.state.location.search).toEqual({ kind: 'Job' });
    });
    await waitFor(() => {
      expect(screen.getByTestId('dead-letter-count')).toHaveTextContent('1 dead letter');
    });
  });
});
