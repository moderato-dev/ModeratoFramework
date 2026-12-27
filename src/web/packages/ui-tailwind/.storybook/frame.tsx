import type { Preview } from '@storybook/react-vite';
import { UiProvider } from '@moderato-dev/ui-contracts';
import { ToastProvider } from '@moderato-dev/ui-contracts/components';

/** What every Storybook with these components shares: the axe rules and the frame around a story. */
export const preview: Preview = {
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
    (Story, { parameters }) => (
      <UiProvider navigate={() => undefined}>
        <ToastProvider>
          {parameters.layout === 'fullscreen' ? (
            <Story />
          ) : (
            <main>
              <Story />
            </main>
          )}
        </ToastProvider>
      </UiProvider>
    ),
  ],
};
