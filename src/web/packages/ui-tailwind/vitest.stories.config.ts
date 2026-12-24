import { storyTests } from '@moderato-dev/ui-story-tests';
import { mergeConfig } from 'vitest/config';
import viteConfig from './vite.config.js';

export default mergeConfig(viteConfig, await storyTests(import.meta.dirname));
