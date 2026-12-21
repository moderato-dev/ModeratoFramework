/** A Storybook `stories` entry: where the contract stories of this package are. */
export interface ContractStoriesEntry {
  directory: string;
  files: string;
  titlePrefix: string;
}

/**
 * The contract stories, for an adapter's `.storybook/main.ts`: `stories: [contractStories(), …]`.
 * Only this package's stories load: the folder is the package's own and the pattern is fixed.
 */
export function contractStories(): ContractStoriesEntry {
  return {
    directory: import.meta.dirname,
    files: '**/*.stories.tsx',
    titlePrefix: 'Contracts',
  };
}
