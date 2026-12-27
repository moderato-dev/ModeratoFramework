import { screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { fakeHost, performanceId, renderAt } from '../../../test/app.js';

async function typeDate(testId: string, digits: string) {
  const [first] = within(screen.getByTestId(testId)).getAllByRole('spinbutton');
  await userEvent.click(first!);
  await userEvent.keyboard(digits); // month, day, year: each segment moves on by itself
}

async function fillCode(validFrom: string, validUntil: string) {
  await userEvent.type(await screen.findByTestId('code-code'), 'WRONGDATES');
  await userEvent.type(screen.getByTestId('code-percentage'), '10');
  await typeDate('code-from', validFrom);
  await typeDate('code-until', validUntil);
  await userEvent.type(screen.getByTestId('code-max'), '5');
  await userEvent.click(screen.getByTestId('create-code'));
}

describe('Discount codes', () => {
  it('lists codes with their redemptions and deactivates one', async () => {
    const { host } = await renderAt('/backoffice/discount-codes');
    expect(await screen.findByRole('rowheader', { name: 'WELCOME10' })).toBeInTheDocument();
    expect(screen.getByRole('gridcell', { name: '3 / 100' })).toBeInTheDocument();
    expect(screen.getByRole('gridcell', { name: 'Every performance' })).toBeInTheDocument();
    expect(screen.getByRole('gridcell', { name: 'Spring Gala' })).toBeInTheDocument();
    await userEvent.click(screen.getByTestId('deactivate-WELCOME10'));
    await waitFor(() => {
      expect(
        host.calls.some((c) => c.path === '/api/reservations/discount-codes/dc1/deactivate'),
      ).toBe(true);
    });
  });

  it('shows why deactivating a code failed', async () => {
    const host = fakeHost();
    const refusing: typeof host = {
      ...host,
      fetch: (request) =>
        request.url.endsWith('/deactivate')
          ? Promise.resolve(
              Response.json(
                { status: 422, title: 'Unprocessable', detail: 'The code is already inactive.' },
                { status: 422, headers: { 'Content-Type': 'application/problem+json' } },
              ),
            )
          : host.fetch(request),
    };
    await renderAt('/backoffice/discount-codes', refusing);

    await userEvent.click(await screen.findByTestId('deactivate-WELCOME10'));

    expect(await screen.findByRole('alert')).toHaveTextContent('The code is already inactive.');
  });

  it('refuses a code with unusual characters inline', async () => {
    await renderAt('/backoffice/discount-codes');
    await userEvent.type(await screen.findByTestId('code-code'), 'no spaces!');
    await userEvent.click(screen.getByTestId('create-code'));
    const code = await screen.findByTestId('code-code');
    await waitFor(() => {
      expect(code).toHaveAttribute('aria-invalid', 'true');
    });
  });

  it('refuses a valid-until date before valid-from at the field and sends nothing', async () => {
    const { host } = await renderAt('/backoffice/discount-codes');

    await fillCode('01202027', '01102027');

    await waitFor(() => {
      expect(screen.getByTestId('code-until')).toHaveTextContent(
        'Valid until must be on or after Valid from.',
      );
    });
    expect(host.calls.some((c) => c.method === 'POST')).toBe(false);
  });

  it.each([
    ['one performance', performanceId],
    ['every performance', null],
  ])('creates a code for %s', async (_, chosen) => {
    const { host } = await renderAt('/backoffice/discount-codes');
    if (chosen !== null) {
      const performance = await screen.findByTestId('code-performance');
      await waitFor(() => {
        expect(performance).toHaveTextContent('Spring Gala, ');
      });
      await userEvent.selectOptions(performance, chosen);
    }

    await fillCode('01202027', '01202027');

    await waitFor(() => {
      expect(
        host.calls.find((c) => c.method === 'POST' && c.path === '/api/reservations/discount-codes')
          ?.body,
      ).toMatchObject({ performanceId: chosen });
    });
    expect(
      host.calls.find((c) => c.method === 'QUERY' && c.path === '/api/catalog/performances')?.body,
    ).toMatchObject({ state: 'OnSale' });
  });

  it('still creates a code for every performance when the performances cannot be loaded', async () => {
    const host = fakeHost();
    const failing: typeof host = {
      ...host,
      fetch: (request) =>
        request.url.endsWith('/api/catalog/performances')
          ? Promise.resolve(Response.json({ status: 400 }, { status: 400 }))
          : host.fetch(request),
    };
    await renderAt('/backoffice/discount-codes', failing);

    await fillCode('01202027', '01202027');

    await waitFor(() => {
      expect(host.calls.find((c) => c.method === 'POST')?.body).toMatchObject({
        performanceId: null,
      });
    });
  });

  it('accepts a code that is valid for one day', async () => {
    const { host } = await renderAt('/backoffice/discount-codes');

    await fillCode('01202027', '01202027');

    await waitFor(() => {
      expect(
        host.calls.some(
          (c) => c.method === 'POST' && c.path === '/api/reservations/discount-codes',
        ),
      ).toBe(true);
    });
  });
});
