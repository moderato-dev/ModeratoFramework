import { contractStories } from '@moderato-dev/ui-contracts/storybook';
import { moderatoUi } from '@moderato-dev/ui-contracts/vite';
import type { StorybookConfig } from '@storybook/react-vite';

const relativeTo = import.meta.dirname;

const config: StorybookConfig = {
  framework: '@storybook/react-vite',
  stories: [
    contractStories({ relativeTo }),
    contractStories({
      relativeTo,
      components: import.meta.resolve('@moderato-dev/ui-markdown-contracts/components'),
    }),
    '../../ui-tailwind/src/**/*.stories.tsx',
    '../../account/src/**/*.stories.tsx',
  ],
  addons: ['@storybook/addon-a11y'],
  // Its page would be a second list of the components, without `noindex`.
  features: { componentsManifest: false },
  // Public and the same for every build of a tag: nothing about the machine or the repository in the output.
  core: { disableTelemetry: true, disableProjectJson: true },
  viteFinal: (vite) => ({
    ...vite,
    plugins: [
      ...(vite.plugins ?? []),
      moderatoUi({
        combine: ['@moderato-dev/ui-tailwind', '@moderato-dev/ui-markdown'],
        typesFile: false,
      }),
    ],
  }),
};

export default config;
