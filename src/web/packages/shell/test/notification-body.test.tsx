import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { NotificationBody } from '../src/notifications/notification-body.js';

function show(text: string) {
  render(<NotificationBody text={text} testId="body" />);
  return screen.getByTestId('body');
}

describe('The body of a notification', () => {
  it('shows an escaped value inside bold without the backslash', () => {
    expect(show('**Ticket T\\_1**').querySelector('strong')?.textContent).toBe('Ticket T_1');
  });

  it('shows an escaped value inside link text and link address', () => {
    const link = show('[a\\[1\\]](https://x.example/a\\_b)').querySelector('a');
    expect(link?.textContent).toBe('a[1]');
    expect(link?.getAttribute('href')).toBe('https://x.example/a_b');
  });

  it('shows a list that follows a text line without a blank line', () => {
    const body = show('Items:\n- one\n- two');
    expect(body.textContent).toBe('Items:onetwo');
    expect(Array.from(body.querySelectorAll('li')).map((li) => li.textContent)).toEqual([
      'one',
      'two',
    ]);
  });

  it('shows an unclosed bold followed by many escaped characters without freezing', () => {
    const text = `**${'\\_'.repeat(50)}`;
    const started = Date.now();
    expect(show(text).textContent).toBe(`**${'_'.repeat(50)}`);
    expect(Date.now() - started).toBeLessThan(1000);
  });
});
