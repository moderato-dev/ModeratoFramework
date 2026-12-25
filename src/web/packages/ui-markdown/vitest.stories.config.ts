import { fileURLToPath } from 'node:url';
import { storyTests } from '@moderato-dev/ui-story-tests';
import { mergeConfig } from 'vitest/config';
import viteConfig from './vite.config.js';

export default mergeConfig(mergeConfig(viteConfig, await storyTests(import.meta.dirname)), {
  // The base components too: a package found later reloads the page and fails the story.
  optimizeDeps: { entries: [fileURLToPath(import.meta.resolve('@moderato-dev/ui-tailwind'))] },
});
