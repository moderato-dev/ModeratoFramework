import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderAt } from '../../../test/app.js';

describe('The list of notification texts', () => {
  it.each([
    ['/notification-templates', '/notification-templates'],
    ['/platform-notification-templates', '/platform-notification-templates'],
  ])(
    '%s shows every notification with its goal and links to the text per channel',
    async (path, link) => {
      render((await renderAt(path)).element);

      const mail = await screen.findByTestId('text-shop.ticket-assigned-mail');
      expect(mail).toHaveAttribute('href', `${link}/shop.ticket-assigned/mail/en`);
      expect(screen.getByTestId('text-shop.ticket-assigned-inbox')).toHaveAttribute(
        'href',
        `${link}/shop.ticket-assigned/inbox/en`,
      );
      const table = screen.getByTestId('template-texts');
      expect(table).toHaveTextContent('A ticket is assigned to you.');
      expect(table).toHaveTextContent('Nederlands');
      expect(table).toHaveTextContent('Read only');
    },
  );
});
