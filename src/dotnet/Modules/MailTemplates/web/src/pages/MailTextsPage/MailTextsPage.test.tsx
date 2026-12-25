import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderAt } from '../../../test/app.js';

describe('The list of mail texts', () => {
  it.each([
    ['/mail-templates', '/mail-templates'],
    ['/platform-mail-templates', '/platform-mail-templates'],
  ])('%s shows every mail with its goal and links to its text', async (path, link) => {
    render((await renderAt(path)).element);

    const mail = await screen.findByTestId('mail-shop.order-placed');
    expect(mail).toHaveAttribute('href', `${link}/shop.order-placed/en`);
    const table = screen.getByTestId('mail-texts');
    expect(table).toHaveTextContent('Sent when a customer placed an order.');
    expect(table).toHaveTextContent('Nederlands');
    expect(table).toHaveTextContent('Read only');
  });
});
