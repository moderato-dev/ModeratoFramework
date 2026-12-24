import { dirname, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

/** A Storybook `stories` entry: where the contract stories of this package are. */
export interface ContractStoriesEntry {
  directory: string;
  files: string;
  titlePrefix: string;
}

export interface ContractStoriesOptions {
  /** The `.storybook` folder: Storybook's Vitest add-on finds no story by an absolute path. */
  relativeTo?: string;
  /** The `./components` entry of a UI module's contract package (`import.meta.resolve`); default: the base contracts. */
  components?: string;
}

/** The contract stories, for `.storybook/main.ts`: `stories: [contractStories({ relativeTo: import.meta.dirname }), …]`. */
export function contractStories({
  relativeTo,
  components = import.meta.url,
}: ContractStoriesOptions = {}): ContractStoriesEntry {
  const directory = dirname(fileURLToPath(components));
  return {
    directory: relativeTo ? relative(relativeTo, directory) : directory,
    files: '**/*.stories.tsx',
    titlePrefix: 'Contracts',
  };
}
