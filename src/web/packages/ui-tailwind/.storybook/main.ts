import { contractStories } from '@moderato-dev/ui-contracts/storybook';
import { moderatoUi } from '@moderato-dev/ui-contracts/vite';
import type { StorybookConfig } from '@storybook/react-vite';

const config: StorybookConfig = {
  framework: '@storybook/react-vite',
  stories: [contractStories({ relativeTo: import.meta.dirname }), '../src/**/*.stories.tsx'],
  addons: ['@storybook/addon-a11y'],
  core: { disableTelemetry: true },
  viteFinal: (vite) => ({
    ...vite,
    plugins: [
      ...(vite.plugins ?? []),
      moderatoUi({ combine: ['./src/index.ts'], typesFile: false }),
    ],
  }),
};

export default config;
