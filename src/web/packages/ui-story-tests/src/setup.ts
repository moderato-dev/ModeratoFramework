import { afterEach, expect, inject } from 'vitest';

declare module 'vitest' {
  interface ProvidedContext {
    screenshots: boolean;
  }
  interface TaskMeta {
    storyId?: string;
    reports?: { type: string; status: string }[];
  }
}

// The image is the whole viewport: dialogs and menus are drawn outside the story, focus rings around it.
Object.assign(document.body.style, {
  boxSizing: 'border-box',
  minHeight: '100vh',
  padding: '1rem',
});

afterEach(async ({ task }) => {
  const { storyId, reports } = task.meta;
  if (!storyId) {
    return;
  }
  if (inject('screenshots')) {
    const scheme = matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
    await expect.element(document.body).toMatchScreenshot(`${scheme}/${storyId}`);
  }
  if (task.result?.state !== 'fail') {
    expect(
      reports?.find(({ type }) => type === 'a11y')?.status,
      "axe ran and passed: .storybook has the addon-a11y and `a11y: { test: 'error' }`",
    ).toBe('passed');
  }
});
