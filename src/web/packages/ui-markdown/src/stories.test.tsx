import { contractStories } from '@moderato-dev/ui-contracts/storybook';
import { composeStories, setProjectAnnotations } from '@storybook/react-vite';
import { act, render } from '@testing-library/react';
import axe from 'axe-core';
import { globSync } from 'node:fs';
import { join } from 'node:path';
import type { ComponentType } from 'react';
import { describe, expect, it } from 'vitest';
import preview from '../.storybook/preview.js';

setProjectAnnotations(preview);

type StoryModule = Parameters<typeof composeStories>[0];

async function loadStories(): Promise<(readonly [string, ComponentType])[]> {
  const { directory, files } = contractStories({
    components: import.meta.resolve('@moderato-dev/ui-markdown-contracts/components'),
  });
  const sources = globSync(files, { cwd: directory }).map((file) => join(directory, file));
  const modules = await Promise.all(
    sources.map(async (file) => [file, (await import(file)) as StoryModule] as const),
  );
  return modules.flatMap(([file, module]) =>
    Object.entries(composeStories(module)).map(
      ([name, Story]) => [`${file.split('/').pop()} › ${name}`, Story as ComponentType] as const,
    ),
  );
}

const stories = await loadStories();

// jsdom has no layout or colours: contrast is checked by the Storybook a11y addon in a real browser.
const jsdomAxe: axe.RunOptions = {
  // jsdom does not load the document of a frame.
  iframes: false,
  runOnly: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa', 'best-practice'],
  rules: { 'color-contrast': { enabled: false } },
};

describe('Every story', () => {
  it('exists for every contract', () => {
    expect(stories.length).toBeGreaterThanOrEqual(19);
  });

  it.each(stories)('%s renders without axe violations', async (_, Story) => {
    const { container } = render(<Story />);
    await act(async () => {
      await new Promise((resolve) => setTimeout(resolve, 0));
    });
    const results = await axe.run(container.ownerDocument.body, jsdomAxe);
    const violations = results.violations.map(
      (v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`,
    );
    expect(violations).toEqual([]);
  });
});
