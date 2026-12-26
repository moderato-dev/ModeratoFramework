import { join } from 'node:path';
import { RuleTester } from 'eslint';
import tseslint from 'typescript-eslint';
import { describe, it } from 'vitest';
import { featureBoundaries } from '../src/rules/feature-boundaries.js';

RuleTester.describe = describe;
RuleTester.it = it;
RuleTester.itOnly = it.only;

const root = join(process.cwd(), 'virtual', 'features-accounts');
const file = join(root, 'src', 'components', 'AccountList.tsx');
const options = [{ packageName: '@acme/features-accounts', packageRoot: root }];

const tester = new RuleTester({
  languageOptions: { parser: tseslint.parser, parserOptions: { ecmaFeatures: { jsx: true } } },
});

tester.run('feature-boundaries', featureBoundaries, {
  valid: [
    {
      name: 'ui-contracts',
      code: "import { Button } from '@moderato-dev/ui-contracts/components';",
      filename: file,
      options,
    },
    {
      name: 'the contract package of a UI module',
      code: "import { Map } from '@acme/ui-map-contracts/components';",
      filename: file,
      options,
    },
    {
      name: 'the shell',
      code: "import { useAuth } from '@moderato-dev/shell';",
      filename: file,
      options,
    },
    {
      name: 'an adapter where allowed (tests render through a real adapter)',
      code: "import { visiblePages } from '@moderato-dev/ui-tailwind';",
      filename: file,
      options: [{ ...options[0], allowAdapters: true }],
    },
    {
      name: 'a shared utility package',
      code: "import { money } from '@acme/utils';",
      filename: file,
      options,
    },
    {
      name: 'a third-party library',
      code: "import { useQuery } from '@tanstack/react-query';",
      filename: file,
      options,
    },
    {
      name: 'a file inside the package',
      code: "import { x } from '../hooks/useX.js';",
      filename: file,
      options,
    },
    {
      name: 'its own public surface',
      code: "import { x } from '@acme/features-accounts';",
      filename: file,
      options,
    },
  ],
  invalid: [
    {
      name: 'another feature',
      code: "import { CustomerCard } from '@acme/features-customers';",
      filename: file,
      options,
      errors: [{ messageId: 'otherFeature', data: { name: '@acme/features-customers' } }],
    },
    {
      name: 'another feature through a re-export',
      code: "export { CustomerCard } from '@acme/features-customers';",
      filename: file,
      options,
      errors: [{ messageId: 'otherFeature' }],
    },
    {
      name: 'another feature through a dynamic import',
      code: "const m = import('@acme/features-customers');",
      filename: file,
      options,
      errors: [{ messageId: 'otherFeature' }],
    },
    {
      name: 'a UI adapter instead of the contracts',
      code: "import { Button } from '@moderato-dev/ui-tailwind';",
      filename: file,
      options,
      errors: [{ messageId: 'adapter', data: { name: '@moderato-dev/ui-tailwind' } }],
    },
    {
      name: 'an implementation of a UI module instead of its contracts',
      code: "import { Map } from '@acme/ui-map-leaflet';",
      filename: file,
      options,
      errors: [{ messageId: 'adapter', data: { name: '@acme/ui-map-leaflet' } }],
    },
    {
      name: 'a deep import past the public surface',
      code: "import { x } from '@moderato-dev/shell/src/auth/internal.js';",
      filename: file,
      options,
      errors: [{ messageId: 'deepImport', data: { name: '@moderato-dev/shell' } }],
    },
    {
      name: 'a relative path that leaves the package',
      code: "import { x } from '../../../web/features/customers/src/index.js';",
      filename: file,
      options,
      errors: [{ messageId: 'outsidePackage' }],
    },
  ],
});
