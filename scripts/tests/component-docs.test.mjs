import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { repoRoot } from '../lib/paths.mjs';
import { chipContract, paths, writeComponentDocsRepo } from './fixtures/component-docs-repo.mjs';

// #339 / ADR-0060: the contract is the spec; every page about a component is made from it.
const root = join(repoRoot(import.meta.url), '..');
const script = join(root, 'scripts/component-docs.mjs');
const page = `${paths.references}/components/Chip.md`;
const catalogue = `${paths.references}/components.md`;

/** Runs `use` with the script bound to a temporary repository. */
function inRepo(changes, use) {
  const repo = mkdtempSync(join(tmpdir(), 'component-docs-'));
  const run = (...args) => spawnSync(process.execPath, [script, ...args], { encoding: 'utf8', env: { ...process.env, MODERATO_REPO_ROOT: repo } });
  const read = (file) => (existsSync(join(repo, file)) ? readFileSync(join(repo, file), 'utf8') : undefined);
  try {
    writeComponentDocsRepo(repo, changes);
    return use({ run, read, write: (file, text) => writeFileSync(join(repo, file), text) });
  } finally { rmSync(repo, { recursive: true, force: true }); }
}

const problemsOf = (changes) => inRepo(changes, ({ run }) => run('--check')).stderr;
const withChip = (from, to) => {
  assert.ok(chipContract.includes(from), `the fixture contains ${from}`);
  return { [paths.chip]: chipContract.replace(from, to) };
};

describe('A contract without complete texts fails the check, naming the place', () => {
  for (const [what, from, to, message] of [
    ['a component without a text', ' * A short label the user can remove. For a state that never changes: `Badge`.\n', '', /Chip\.contract\.ts: ChipProps has no text/],
    ['a component without a doc at all', /\/\*\*\n \* A short[\s\S]*?\*\/\n/.exec(chipContract)[0], '', /ChipProps has no text/],
    ['a prop', '  /** Translated text. */\n', '', /ChipProps\.label has no text/],
    ['a prop with only a tag', 'How it looks. @default', '@default', /ChipProps\.look has no text/],
    ['an event', '  /** The user removed the chip. */\n', '', /ChipProps\.onRemove has no text/],
    ['a type of a prop', '/** One icon of a chip. */\n', '', /ChipIcon has no text/],
    ['a member of such a type', '  /** Which picture. */\n', '', /ChipIcon\.id has no text/],
    ['the keyboard tag', ' * @keyboard Delete removes the chip.\n', '', /ChipProps has no @keyboard/],
    ['the accessibility tag', ' * @a11y A `<button>` named by `label`.\n', '', /ChipProps has no @a11y/],
    ['the text behind a tag', '@a11y A `<button>` named by `label`.', '@a11y', /ChipProps has no @a11y/],
    ['an unknown tag', '@keyboard', '@keybord', /ChipProps has an unknown tag @keybord/],
    ['code the reader cannot read', '  label: string;', '  label(): string;', /ChipProps: cannot read "label\(\)/],
  ])
    test(what, () => assert.match(problemsOf(withChip(from, to)), message));

  test('every behaviour tag', () =>
    assert.match(problemsOf({ [paths.chip]: chipContract.replace(/ \* @behaviour .*\n/g, '') }), /ChipProps has no @behaviour/));
  test('a prop that every component inherits', () =>
    assert.match(problemsOf({ [paths.base]: '/** Shared. */\nexport interface BaseProps {\n  testId?: string;\n}\n' }), /base\.ts: BaseProps\.testId has no text/));
  test('a component without a contract', () =>
    assert.match(problemsOf({ [paths.chip]: null }), /Chip has no contract/));
  test('a component without an example', () => {
    assert.match(problemsOf({ [paths.stories]: null }), /Chip has no story/);
    assert.match(problemsOf({ [paths.stories]: 'export const Chips: Story = { render: () => <Chips /> };\n' }), /Chip has no story/);
  });
  test('and nothing is written', () => inRepo(withChip('  /** Translated text. */\n', ''), ({ run, read }) => {
    assert.equal(run().status, 1);
    assert.equal(read(page), undefined);
  }));
});

describe('The page of a component', () => {
  const text = inRepo({}, ({ run, read }) => { run(); return read(page) ?? ''; });

  test('says what it is and how to import it', () => {
    assert.match(text, /^# Chip\n/);
    assert.match(text, /\nA short label the user can remove\. For a state that never changes: `Badge`\.\n/);
    assert.match(text, /import \{ Chip \} from '@moderato-dev\/ui-contracts\/components';/);
  });
  test('lists the props with type, default and text, the required ones marked', () => {
    assert.match(text, /\n\|`label` \(required\)\|`string`\|\|Translated text\.\|\n/);
    assert.match(text, /\n\|`look`\|`'plain' \\\| 'strong'`\|`'plain'`\|How it looks\.\|\n/);
    assert.match(text, /\n\|`render`\|`\(state: \{ isOpen: boolean; count: number \}\) => ReactNode`\|/);
  });
  test('lists a prop with a quoted name', () =>
    assert.match(text, /\n\|`aria-label`\|`string`\|\|Name for screen readers\.\|\n/));
  test('lists the inherited props, without the ones left out', () => {
    assert.match(text, /\n\|`testId`\|`string`\|\|Id for tests\.\|\n/);
    assert.doesNotMatch(text, /hint/);
  });
  test('lists the events apart from the props', () =>
    assert.match(text, /## Events\n[^#]*\n\|`onRemove`\|`\(\) => void`\|\|The user removed the chip\.\|/));
  test('gives the behaviour per kind', () => {
    assert.match(text, /\n- Keyboard: Delete removes the chip\.\n/);
    assert.match(text, /\n- Accessibility: A `<button>` named by `label`\.\n/);
    assert.match(text, /\n- Stays until the caller removes it\.\n- Shows one icon at most\.\n/);
  });
  test('shows the types its props use', () =>
    assert.match(text, /## Types\n\n```ts\n\/\*\* One icon of a chip\. \*\/\nexport interface ChipIcon \{/));
  test('shows the first two uses of the stories', () => {
    assert.match(text, /<Chip label="Plain" \/>/);
    assert.match(text, /<Chip\n {2}label="Removable"\n {2}onRemove=\{\(\) => \{\n {4}remove\(\);\n {2}\}\}\n\/>/);
    assert.doesNotMatch(text, /Third/);
  });
});

describe('The other outputs', () => {
  test('the catalogue has one line per component', () => inRepo({}, ({ run, read }) => {
    run();
    assert.match(read(catalogue), /\n- \[Chip\]\(components\/Chip\.md\): A short label the user can remove\. For a state that never changes: `Badge`\.\n/);
  }));
  test('the catalogue names the package of a component of a UI module, and only of those', () => {
    const module = 'src/web/packages/ui-map-contracts';
    const files = {
      [`${module}/package.json`]: '{ "name": "@moderato-dev/ui-map-contracts", "moderato": { "uiContracts": true } }\n',
      [`${module}/src/components.ts`]: "export const Map = unboundComponent('Map');\n",
      [`${module}/src/Map/Map.contract.ts`]: '/**\n * A map.\n * @keyboard None.\n * @a11y None.\n * @behaviour None.\n */\nexport interface MapProps {}\n',
      [`${module}/src/Map/Map.stories.tsx`]: 'export const Basic = { render: () => <Map /> };\n',
    };
    inRepo(files, ({ run, read }) => {
      run();
      assert.match(read(catalogue), /\n- \[Map\]\(components\/Map\.md\): A map\. \(UI module: `@moderato-dev\/ui-map-contracts`\)\n/);
      assert.equal(read(catalogue).match(/UI module: /g).length, 1);
    });
  });
  test('Storybook gets the texts and a docs page per component', () => inRepo({}, ({ run, read }) => {
    run();
    assert.match(read(paths.data), /Delete removes the chip\./);
    assert.match(read(paths.docsStories), /export const Chip: Story = \{ render: \(\) => <ContractDocs name="Chip" \/> \};/);
  }));
});

describe('Outdated pages fail the check', () => {
  test('a fresh result passes', () => inRepo({}, ({ run }) => {
    assert.equal(run().status, 0);
    const { status, stderr } = run('--check');
    assert.equal(status, 0, stderr);
  }));
  test('a missing page', () => inRepo({}, ({ run }) => {
    const { status, stderr } = run('--check');
    assert.equal(status, 1);
    assert.match(stderr, /components\/Chip\.md is out of date\. Run: node scripts\/component-docs\.mjs/);
  }));
  test('a changed contract', () => inRepo({}, ({ run, write }) => {
    run();
    write(paths.chip, chipContract.replace('Translated text.', 'The text.'));
    assert.match(run('--check').stderr, /components\/Chip\.md is out of date/);
  }));
  test('the page of a component that is gone, which a run removes', () => inRepo({}, ({ run, read, write }) => {
    run();
    const old = `${paths.references}/components/Old.md`;
    write(old, '# Old\n');
    assert.match(run('--check').stderr, /components\/Old\.md is out of date/);
    run();
    assert.equal(read(old), undefined);
  }));
});

test('this repository: every contract is documented and every page is up to date', () => {
  const { status, stderr } = spawnSync(process.execPath, [script, '--check'], { encoding: 'utf8' });
  assert.equal(status, 0, stderr);
});

test('docs-check runs the check', () =>
  assert.match(readFileSync(join(root, 'scripts/docs-check.mjs'), 'utf8'), /'component-docs\.mjs'/));

test('the custom tags are declared for TSDoc tools', () => {
  const { tagDefinitions } = JSON.parse(readFileSync(join(root, 'src/web/packages/ui-contracts/tsdoc.json'), 'utf8'));
  assert.deepEqual(tagDefinitions.map(({ tagName }) => tagName), ['@keyboard', '@a11y', '@behaviour']);
});
