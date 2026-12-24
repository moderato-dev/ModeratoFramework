import '@moderato-dev/ui-tailwind/styles.css';
import type { Preview } from '@storybook/react-vite';

const preview: Preview = {
  parameters: {
    // WCAG 2.2 AA: an axe violation fails the story (in Storybook and in the Vitest a11y run).
    a11y: {
      test: 'error',
      options: {
        runOnly: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa', 'best-practice'],
      },
    },
    layout: 'fullscreen',
  },
};

export default preview;
