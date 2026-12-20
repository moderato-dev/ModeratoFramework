import { composeStories, setProjectAnnotations } from '@storybook/react-vite';
import { act, render } from '@testing-library/react';
import axe from 'axe-core';
import type { ComponentType } from 'react';
import { describe, expect, it } from 'vitest';
import preview from '../.storybook/preview.js';

setProjectAnnotations(preview);

type StoryModule = Parameters<typeof composeStories>[0];
const modules = import.meta.glob<StoryModule>('../stories/*.stories.tsx', { eager: true });

const stories = Object.entries(modules).flatMap(([file, module]) =>
  Object.entries(composeStories(module)).map(
    ([name, Story]) => [`${file.replace('../stories/', '')} › ${name}`, Story as ComponentType] as const,
  ),
);

/** jsdom has no layout or colours: contrast is checked by the Storybook a11y addon in a real browser. */
const jsdomAxe: axe.RunOptions = {
  runOnly: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa', 'best-practice'],
  rules: { 'color-contrast': { enabled: false } },
};

describe('Every story', () => {
  it('exists for every contract group', () => {
    expect(stories.length).toBeGreaterThan(40);
  });

  it.each(stories)('%s renders without axe violations', async (_, Story) => {
    const { container } = render(<Story />);
    await act(async () => {
      await new Promise((resolve) => setTimeout(resolve, 0));
    });
    const results = await axe.run(container.ownerDocument.body, jsdomAxe);
    const violations = results.violations.map((v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`);
    expect(violations).toEqual([]);
  });
});
