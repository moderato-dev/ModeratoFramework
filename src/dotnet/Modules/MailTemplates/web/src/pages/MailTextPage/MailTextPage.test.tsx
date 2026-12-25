import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { backend, renderAt } from '../../../test/app.js';

const path = '/mail-templates/shop.order-placed/en';
const api = '/texts/shop.order-placed/en';

async function open(options: Parameters<typeof backend>[0] = {}, at = path) {
  const server = backend(options);
  render((await renderAt(at, server.fetch)).element);
  return { ...server, body: await screen.findByTestId('mail-text-body') };
}

describe('The text of a mail', () => {
  it('is saved with a field chosen from the list, for the version that was read', async () => {
    const { calls, body } = await open();
    await userEvent.type(body, ' for {{{{num{Enter}');
    await userEvent.click(screen.getByTestId('mail-text-save'));

    await waitFor(() => {
      expect(calls).toEqual([
        {
          method: 'PUT',
          path: api,
          ifMatch: '"0"',
          body: { subject: 'Order {{ number }}', body: 'Thank you for {{ number }}' },
        },
      ]);
    });
    await waitFor(() => {
      expect(screen.getByTestId('mail-text-origin')).toHaveTextContent(
        'the text of the organisation',
      );
      expect(screen.getByTestId('mail-text-save')).toBeDisabled();
    });
  });

  it('is changed for the whole platform on the page of the platform', async () => {
    const { calls, body } = await open({}, `/platform${path.replace('/', '-')}`);
    await userEvent.type(body, '!');
    await userEvent.click(screen.getByTestId('mail-text-save'));

    await waitFor(() => {
      expect(calls).toMatchObject([{ method: 'PUT', path: `/platform${api}` }]);
    });
  });

  it('shows at the field what the server refuses', async () => {
    const { body } = await open({ isRefused: true });
    await userEvent.type(body, ' {{{{ total }}');
    await userEvent.click(screen.getByTestId('mail-text-save'));

    await waitFor(() => {
      expect(body).toHaveAccessibleDescription(/total is not a field of this mail/);
    });
    expect(screen.getByTestId('mail-text-problem')).toBeVisible();
  });

  it('is shown as a mail before it is saved', async () => {
    const { calls, body } = await open();
    await userEvent.type(body, '!');
    await userEvent.click(screen.getByTestId('mail-text-preview'));

    expect(await screen.findByTestId('preview-html')).toHaveAttribute('srcdoc', '<p>Hello</p>');
    expect(screen.getByTestId('preview-subject')).toHaveTextContent('Order 42');
    expect(calls).toMatchObject([{ path: `${api}/preview`, body: { body: 'Thank you!' } }]);
  });

  it('goes to the admin as a test mail', async () => {
    const { calls } = await open();
    await userEvent.click(screen.getByTestId('mail-text-test'));

    expect(await screen.findByTestId('test-sent')).toBeVisible();
    expect(calls).toMatchObject([{ method: 'POST', path: `${api}/test-mail` }]);
  });

  it('says why a test mail was not sent', async () => {
    await open({ isRefused: true });
    await userEvent.click(screen.getByTestId('mail-text-test'));

    expect(await screen.findByTestId('test-problem')).toBeVisible();
    expect(screen.queryByTestId('test-sent')).toBeNull();
  });

  it('goes back to the original after a question', async () => {
    const { calls } = await open({ shown: { origin: 'Tenant', version: 4 } });
    await userEvent.click(screen.getByTestId('mail-text-reset'));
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

  it('warns when the original changed after the text was written', async () => {
    await open({ shown: { origin: 'Tenant', isOutdated: true } });
    expect(screen.getByTestId('mail-text-outdated')).toBeVisible();
  });

  it('can only be read when the app chose so', async () => {
    const { body } = await open({ shown: { canEdit: false } });

    expect(body).toHaveAttribute('readonly');
    expect(screen.getByTestId('mail-text-read-only')).toBeVisible();
    expect(screen.queryByTestId('mail-text-save')).toBeNull();
    expect(screen.queryByTestId('original-use')).toBeNull();
    expect(screen.getByTestId('mail-text-preview')).toBeEnabled();
  });
});
