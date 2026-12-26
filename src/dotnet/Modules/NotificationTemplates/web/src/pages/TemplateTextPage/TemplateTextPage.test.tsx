import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { backend, renderAt } from '../../../test/app.js';

const path = '/notification-templates/shop.ticket-assigned/mail/en';
const api = '/texts/shop.ticket-assigned/mail/en';

async function open(options: Parameters<typeof backend>[0] = {}, at = path) {
  const server = backend(options);
  render((await renderAt(at, server.fetch)).element);
  return { ...server, body: await screen.findByTestId('template-text-body') };
}

describe('The text of a notification', () => {
  it('is saved with a field chosen from the list, for the version that was read', async () => {
    const { calls, body } = await open();
    await userEvent.type(body, ' for {{{{ass{Enter}');
    await userEvent.click(screen.getByTestId('template-text-save'));

    await waitFor(() => {
      expect(calls).toEqual([
        {
          method: 'PUT',
          path: api,
          ifMatch: '"0"',
          body: {
            title: 'Ticket {{ ticket }} assigned',
            body: 'Thank you for {{ assignee }}',
          },
        },
      ]);
    });
    await waitFor(() => {
      expect(screen.getByTestId('template-text-origin')).toHaveTextContent(
        'the text of the organisation',
      );
      expect(screen.getByTestId('template-text-save')).toBeDisabled();
    });
  });

  it('is changed for the whole platform on the page of the platform', async () => {
    const { calls, body } = await open(
      {},
      '/platform-notification-templates/shop.ticket-assigned/mail/en',
    );
    await userEvent.type(body, '!');
    await userEvent.click(screen.getByTestId('template-text-save'));

    await waitFor(() => {
      expect(calls).toMatchObject([{ method: 'PUT', path: `/platform${api}` }]);
    });
  });

  it('shows at the field what the server refuses', async () => {
    const { body } = await open({ isRefused: true });
    await userEvent.type(body, ' {{{{ total }}');
    await userEvent.click(screen.getByTestId('template-text-save'));

    await waitFor(() => {
      expect(body).toHaveAccessibleDescription(/total is not a field of this notification/);
    });
    expect(screen.getByTestId('template-text-problem')).toBeVisible();
  });

  it('is shown with sample values before it is saved', async () => {
    const { calls, body } = await open();
    await userEvent.type(body, '!');
    await userEvent.click(screen.getByTestId('template-text-preview'));

    expect(await screen.findByTestId('preview-body')).toHaveValue('Hello');
    expect(screen.getByTestId('preview-title')).toHaveTextContent('Ticket [ticket] assigned');
    expect(calls).toMatchObject([{ path: `${api}/preview`, body: { body: 'Thank you!' } }]);
  });

  it('says why a preview is not shown', async () => {
    await open({ isRefused: true });
    await userEvent.click(screen.getByTestId('template-text-preview'));

    expect(await screen.findByTestId('preview-problem')).toBeVisible();
  });

  it('goes back to the original after a question', async () => {
    const { calls } = await open({ shown: { origin: 'Tenant', version: 4 } });
    await userEvent.click(screen.getByTestId('template-text-reset'));
    expect(calls).toEqual([]);
    await userEvent.click(screen.getByTestId('reset-confirm'));

    await waitFor(() => {
      expect(calls).toMatchObject([{ method: 'DELETE', path: api, ifMatch: '"4"' }]);
    });
  });

  it('takes an older version or the original back into the editor', async () => {
    const { body } = await open({ shown: { originalBody: 'As the app has it' } });
    await userEvent.click(await screen.findByTestId('use-version-2'));
    expect(body).toHaveValue('Older text');
    expect(screen.queryByTestId('use-version-3')).toBeNull();

    await userEvent.click(screen.getByTestId('original-use'));
    expect(body).toHaveValue('As the app has it');
  });

  it('warns when the text no longer fits the notification', async () => {
    await open({ shown: { origin: 'Tenant', isOutdated: true } });
    expect(screen.getByTestId('template-text-outdated')).toBeVisible();
  });

  it('can only be read when the app chose so', async () => {
    const { body } = await open({ shown: { canEdit: false } });

    expect(body).toHaveAttribute('readonly');
    expect(screen.getByTestId('template-text-read-only')).toBeVisible();
    expect(screen.queryByTestId('template-text-save')).toBeNull();
    expect(screen.queryByTestId('original-use')).toBeNull();
    expect(screen.getByTestId('template-text-preview')).toBeEnabled();
  });

  it('is found per channel: the other channel is another text', async () => {
    await open();
    expect(screen.getByTestId('template-text-channel')).toBeVisible();
  });
});
