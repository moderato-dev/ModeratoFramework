import { contractStories } from '@moderato-dev/ui-contracts/storybook';
import { moderatoUi } from '@moderato-dev/ui-contracts/vite';
import type { StorybookConfig } from '@storybook/react-vite';

const config: StorybookConfig = {
  framework: '@storybook/react-vite',
  stories: [
    contractStories({
      relativeTo: import.meta.dirname,
      components: import.meta.resolve('@moderato-dev/ui-markdown-contracts/components'),
    }),
  ],
  addons: ['@storybook/addon-a11y'],
  core: { disableTelemetry: true },
  viteFinal: (vite) => ({
    ...vite,
    plugins: [
      ...(vite.plugins ?? []),
      moderatoUi({ combine: ['@moderato-dev/ui-tailwind', './src/index.ts'], typesFile: false }),
    ],
  }),
};

export default config;
