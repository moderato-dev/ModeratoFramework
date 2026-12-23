import type { Rule } from 'eslint';

/** Not implemented yet: reports nothing (#388). */
export const shownMutationError: Rule.RuleModule = {
  meta: { type: 'problem', schema: [] },
  create: () => ({}),
};
