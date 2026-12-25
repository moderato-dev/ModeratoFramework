import { moderatoUi } from '@moderato-dev/ui-contracts/vite';
import type { StorybookConfig } from '@storybook/react-vite';

const config: StorybookConfig = {
  framework: '@storybook/react-vite',
  stories: ['../src/**/*.stories.tsx'],
  addons: ['@storybook/addon-a11y'],
  core: { disableTelemetry: true },
  viteFinal: (vite) => ({
    ...vite,
    plugins: [
      ...(vite.plugins ?? []),
      moderatoUi({ combine: ['@moderato-dev/ui-tailwind'], typesFile: false }),
    ],
  }),
};

export default config;
