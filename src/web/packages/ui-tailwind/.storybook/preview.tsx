import type { Preview } from '@storybook/react-vite';
import { ToastProvider, UiProvider } from '@moderato-dev/ui-contracts';
import { tailwindComponents } from '../src/index.js';

const preview: Preview = {
  parameters: {
    // WCAG 2.2 AA: an axe violation fails the story (in Storybook and in the Vitest a11y run).
    a11y: {
      test: 'error',
      options: {
        runOnly: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa', 'best-practice'],
      },
    },
    layout: 'padded',
  },
  decorators: [
    (Story) => (
      <UiProvider components={tailwindComponents} navigate={() => undefined}>
        <ToastProvider>
          <main>
            <Story />
          </main>
        </ToastProvider>
      </UiProvider>
    ),
  ],
};

export default preview;
