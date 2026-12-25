import { fileURLToPath } from 'node:url';
import { storyTests } from '@moderato-dev/ui-story-tests';
import react from '@vitejs/plugin-react';
import { mergeConfig } from 'vitest/config';

const components = fileURLToPath(import.meta.resolve('@moderato-dev/ui-tailwind'));

export default mergeConfig(
  // The components come in through the UI contracts, where the search for packages does not look.
  { plugins: [react()], optimizeDeps: { entries: [components, 'src/**/*.stories.tsx'] } },
  await storyTests(import.meta.dirname),
);
