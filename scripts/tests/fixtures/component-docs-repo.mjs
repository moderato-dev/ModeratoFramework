import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';

const pkg = 'src/web/packages/ui-contracts';

export const paths = {
  package: pkg,
  chip: `${pkg}/src/data/Chip/Chip.contract.ts`,
  stories: `${pkg}/src/data/Chip/Chip.stories.tsx`,
  base: `${pkg}/src/base.ts`,
  data: `${pkg}/src/component-docs.gen.ts`,
  docsStories: `${pkg}/src/Docs.gen.stories.tsx`,
  references: 'claude/plugins/moderato-react/skills/react-frontend/references',
};

/** A documented contract: a component with an own type, an inherited prop and an event. */
export const chipContract = `import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/** One icon of a chip. */
export interface ChipIcon {
  /** Which picture. */
  id: string;
}

/**
 * A short label the user can remove. For a state that never changes: \`Badge\`.
 * @keyboard Delete removes the chip.
 * @a11y A \`<button>\` named by \`label\`.
 * @behaviour Stays until the caller removes it.
 * @behaviour Shows one icon at most.
 */
export interface ChipProps extends Omit<BaseProps, 'hint'> {
  /** Translated text. */
  label: string;
  /** How it looks. @defaultValue \`'plain'\` */
  look?: 'plain' | 'strong';
  /** Picture before the text. */
  icon?: ChipIcon;
  /** Extra content; both forms work. */
  render?: (state: { isOpen: boolean; count: number }) => ReactNode;
  /** Name for screen readers. */
  'aria-label'?: string;
  /** The user removed the chip. */
  onRemove?: () => void;
}
`;

const files = {
  [`${pkg}/package.json`]: '{ "name": "@moderato-dev/ui-contracts", "moderato": { "uiContracts": true } }\n',
  [`${pkg}/src/components.ts`]: "export const Chip: UiComponents['Chip'] = unboundComponent('Chip');\n",
  [paths.base]: `/** Shared by every component. */
export interface BaseProps {
  /** Id for tests. */
  testId?: string;
  /** Left out by the chip. */
  hint?: string;
}
`,
  [paths.chip]: chipContract,
  [paths.stories]: `import { Chip, Stack } from '../../components.js';

export const Chips: Story = {
  render: () => (
    <Stack>
      <Chip label="Plain" />
      <Chip
        label="Removable"
        onRemove={() => {
          remove();
        }}
      />
      <Chip label="Third" />
    </Stack>
  ),
};
`,
  [`${paths.references}/ui-and-styling.md`]: '# UI\n',
};

/** Writes the smallest repository with a contract package; `changes` replaces files, or leaves one out with `null`. */
export function writeComponentDocsRepo(repo, changes = {}) {
  for (const [file, text] of Object.entries({ ...files, ...changes })) {
    if (text === null)
      continue;

    mkdirSync(dirname(join(repo, file)), { recursive: true });
    writeFileSync(join(repo, file), text);
  }
}
