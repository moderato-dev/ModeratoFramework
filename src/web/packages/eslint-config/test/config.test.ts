import { fileURLToPath } from 'node:url';
import { join } from 'node:path';
import { ESLint } from 'eslint';
import { describe, expect, it } from 'vitest';
import { moderato, type ModeratoRole } from '../src/index.js';

const fixtures = fileURLToPath(new URL('./fixtures/', import.meta.url));

async function lint(
  role: ModeratoRole,
  packageDir: string,
  relativeFile: string,
  code: string,
): Promise<string[]> {
  const cwd = join(fixtures, packageDir);
  const eslint = new ESLint({
    cwd,
    overrideConfigFile: true,
    overrideConfig: moderato({ tsconfigRootDir: cwd, role, typeChecked: false }),
  });
  const [result] = await eslint.lintText(code, { filePath: join(cwd, relativeFile) });
  return (result?.messages ?? []).map((m) => m.ruleId ?? m.message);
}

describe('a feature package', () => {
  it('may not import another feature', async () => {
    const rules = await lint(
      'feature',
      'features-accounts',
      'src/index.ts',
      "export { X } from '@acme/features-customers';\n",
    );
    expect(rules).toContain('moderato/feature-boundaries');
  });

  it('may not import a UI adapter', async () => {
    const rules = await lint(
      'feature',
      'features-accounts',
      'src/index.ts',
      "export { Button } from '@moderato-dev/ui-tailwind';\n",
    );
    expect(rules).toContain('moderato/feature-boundaries');
  });

  it('may render its tests through a UI adapter', async () => {
    const rules = await lint(
      'feature',
      'features-accounts',
      'test/AccountsPage.test.tsx',
      "export { visiblePages } from '@moderato-dev/ui-tailwind';\n",
    );
    expect(rules).not.toContain('moderato/feature-boundaries');
  });

  it('renders no HTML elements in its business components', async () => {
    const code = 'export const AccountCard = () => <div>x</div>;\n';
    const rules = await lint(
      'feature',
      'features-accounts',
      'src/components/AccountCard.tsx',
      code,
    );
    expect(rules).toContain('moderato/no-ui-plumbing');
  });

  it('styles nothing in its .ts files either', async () => {
    const code = "export { default as styles } from './accounts.module.css';\n";
    expect(await lint('feature', 'features-accounts', 'src/lib/styles.ts', code)).toContain(
      'moderato/no-ui-plumbing',
    );
  });

  it('may use HTML in stories and tests', async () => {
    const code = 'export const Wrapper = () => <section aria-label="story">x</section>;\n';
    const rules = await lint(
      'feature',
      'features-accounts',
      'src/components/AccountCard.stories.tsx',
      code,
    );
    expect(rules).not.toContain('moderato/no-ui-plumbing');
  });
});

describe('the sign-in pages', () => {
  it.each([
    ['account', 'src/start.tsx', '@moderato-dev/shell'],
    ['account', 'src/start.tsx', '@moderato-dev/api'],
    ['account', 'src/start.tsx', '@acme/features-customers'],
    ['app', 'account/main.tsx', '@moderato-dev/shell'],
    ['app', 'account/main.tsx', '@acme/features-customers'],
    ['app', 'account/main.tsx', '../src/router.js'],
    ['account', 'src/start.tsx', '../../features/customers/src/index.js'],
    ['app', 'account/main.tsx', '../features/customers/src/index.js'],
  ] as const)('as %s: %s may not import %s', async (role, file, source) => {
    const rules = await lint(role, 'features-accounts', file, `import '${source}';\n`);
    expect(rules).toContain('no-restricted-imports');
  });

  it('are the only files of an app with that rule', async () => {
    const rules = await lint(
      'app',
      'features-accounts',
      'src/main.tsx',
      "import '@moderato-dev/shell';\n",
    );
    expect(rules).not.toContain('no-restricted-imports');
  });
});

describe('a UI adapter package', () => {
  it.each([
    ['@tanstack/react-query', "export { useQuery } from '@tanstack/react-query';\n"],
    ['@moderato-dev/api', "export { createApiClient } from '@moderato-dev/api';\n"],
    ['@moderato-dev/shell', "export { useAuth } from '@moderato-dev/shell';\n"],
    ['a feature', "export { X } from '@acme/features-accounts';\n"],
    ['a feature folder', "export { X } from '../../features/accounts/src/index.js';\n"],
  ])('may not import business code: %s', async (_, code) => {
    expect(await lint('ui-adapter', 'ui-acme', 'src/index.ts', code)).toContain(
      'no-restricted-imports',
    );
  });

  it('may not call the network', async () => {
    const code = "export const load = () => fetch('/api');\n";
    expect(await lint('ui-adapter', 'ui-acme', 'src/index.ts', code)).toContain(
      'no-restricted-globals',
    );
  });

  it('may import its own building blocks', async () => {
    const code = "export { Button } from 'react-aria-components';\n";
    expect(await lint('ui-adapter', 'ui-acme', 'src/index.ts', code)).toEqual([]);
  });
});

describe('pages of a feature or an app', () => {
  const lazy = (from: string, name: string) =>
    `import { ${name} } from '${from}';\nexport const page = ${name}(() => import('./Page.js'), 'Page');\n`;

  it.each<ModeratoRole>(['feature', 'app'])(
    'load with lazyPage: lazyRouteComponent reloads the tab by itself when the file is gone (%s)',
    async (role) => {
      const code = lazy('@tanstack/react-router', 'lazyRouteComponent');
      expect(await lint(role, 'features-accounts', 'src/routes.ts', code)).toContain(
        'no-restricted-imports',
      );
      expect(
        await lint(
          role,
          'features-accounts',
          'src/routes.ts',
          lazy('@moderato-dev/shell', 'lazyPage'),
        ),
      ).not.toContain('no-restricted-imports');
    },
  );
});

describe('every React package', () => {
  it('checks accessibility of JSX', async () => {
    const code = 'export const Logo = () => <img src="/logo.svg" />;\n';
    expect(await lint('ui-adapter', 'ui-acme', 'src/Logo.tsx', code)).toContain(
      'jsx-a11y/alt-text',
    );
  });

  it('checks the rules of hooks', async () => {
    const code =
      "import { useState } from 'react';\nexport function C(p: { on: boolean }) { if (p.on) { useState(1); } return null; }\n";
    expect(await lint('ui-adapter', 'ui-acme', 'src/C.tsx', code)).toContain(
      'react-hooks/rules-of-hooks',
    );
  });
});

describe('every package', () => {
  const longFile =
    Array.from({ length: 151 }, (_, i) => `export const a${i} = ${i};`).join('\n') + '\n';

  it.each<ModeratoRole>(['library', 'node', 'e2e'])(
    'fails when a file passes 150 lines of code (%s)',
    async (role) => {
      const eslint = new ESLint({
        cwd: join(fixtures, 'typed'),
        overrideConfigFile: true,
        overrideConfig: moderato({
          tsconfigRootDir: join(fixtures, 'typed'),
          role,
          typeChecked: false,
        }),
      });
      const [result] = await eslint.lintText(longFile, {
        filePath: join(fixtures, 'typed/src/long.ts'),
      });
      expect(result?.messages).toMatchObject([{ ruleId: 'max-lines', severity: 2 }]);
    },
  );

  it.each(['src/Page.test.tsx', 'src/Page.stories.tsx', 'test/backend.ts', 'tests/a.spec.ts'])(
    'lets a test or story be longer: %s',
    async (file) => {
      expect(await lint('library', 'typed', file, longFile)).not.toContain('max-lines');
    },
  );

  it('counts no blank lines or comments toward the file size', async () => {
    const lines = Array.from({ length: 150 }, (_, i) => `export const a${i} = ${i};\n\n// note`);
    expect(await lint('library', 'typed', 'src/spaced.ts', lines.join('\n') + '\n')).not.toContain(
      'max-lines',
    );
  });

  it('skips generated files for the size guard', async () => {
    expect(await lint('library', 'typed', 'src/api.gen.ts', longFile)).not.toContain('max-lines');
  });

  it('requires braces on a one-line if', async () => {
    const code = 'export function f(x: boolean) {\n  if (x) return;\n  return 1;\n}\n';
    expect(await lint('library', 'typed', 'src/guard.ts', code)).toContain('curly');
  });
});

describe('a package of end-to-end flows', () => {
  it('allows a non-null assertion outside its specs too: every file is test code', async () => {
    const code = 'export const first = (ids: string[]) => ids[0]!;\n';
    const rule = '@typescript-eslint/no-non-null-assertion';
    expect(await lint('e2e', 'typed', 'tests/shared/personas.ts', code)).not.toContain(rule);
    expect(await lint('library', 'typed', 'src/personas.ts', code)).toContain(rule);
  });
});

// Type-checked rules build a TypeScript program first: seconds on a loaded CI runner, beyond Vitest's 5 s default.
const typeChecked = { timeout: 30_000 };

describe('type-checked linting', () => {
  it('reports floating promises (strict-type-checked)', typeChecked, async () => {
    const cwd = join(fixtures, 'typed');
    const eslint = new ESLint({
      cwd,
      overrideConfigFile: true,
      overrideConfig: moderato({ tsconfigRootDir: cwd, role: 'library' }),
    });
    const [result] = await eslint.lintFiles(['src/floating.ts']);
    expect(result?.messages.map((m) => m.ruleId)).toContain(
      '@typescript-eslint/no-floating-promises',
    );
  });

  it('leaves formatting to Prettier', typeChecked, async () => {
    const code = 'export const a = 1;;;\nexport const b   =   "x"\n';
    const rules = await lint('library', 'typed', 'src/format.ts', code);
    expect(rules.filter((r) => /semi|quotes|indent/.test(r))).toEqual([]);
  });
});

describe('magic numbers', () => {
  const code = 'export const rows = [1, 2].map((n) => n * 50);\nexport const first = [9][0];\n';
  const rule = '@typescript-eslint/no-magic-numbers';

  it('flags an unnamed number', async () => {
    expect(await lint('library', 'typed', 'src/rows.ts', code)).toContain(rule);
  });

  it('allows -1, 0, 1, 2 and array indexes', async () => {
    const ok =
      'const list = ["x"];\nexport const a = list.length - 1 + 2;\nexport const b = list[0];\nexport const c = -1;\n';
    expect(await lint('library', 'typed', 'src/ok.ts', ok)).not.toContain(rule);
  });

  it('allows a named constant', async () => {
    const named = 'const PAGE_SIZE = 50;\nexport const rows = PAGE_SIZE;\n';
    expect(await lint('library', 'typed', 'src/named.ts', named)).not.toContain(rule);
  });

  it('skips test and story files', async () => {
    expect(await lint('library', 'typed', 'src/rows.test.ts', code)).not.toContain(rule);
  });
});
