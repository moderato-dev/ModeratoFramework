import type { ESLint } from 'eslint';
import { featureBoundaries } from './rules/feature-boundaries.js';
import { noUiPlumbing } from './rules/no-ui-plumbing.js';
import { oneComponent } from './rules/one-component.js';
import { shownMutationError } from './rules/shown-mutation-error.js';
import { testIdQuery } from './rules/test-id-query.js';

export const plugin: ESLint.Plugin = {
  meta: { name: '@moderato-dev/eslint-config', version: '0.1.0' },
  rules: {
    'feature-boundaries': featureBoundaries,
    'no-ui-plumbing': noUiPlumbing,
    'one-component': oneComponent,
    'shown-mutation-error': shownMutationError,
    'test-id-query': testIdQuery,
  },
};
