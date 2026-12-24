import { RuleTester } from 'eslint';
import tseslint from 'typescript-eslint';
import { describe, it } from 'vitest';
import { noUiPlumbing } from '../src/rules/no-ui-plumbing.js';

RuleTester.describe = describe;
RuleTester.it = it;
RuleTester.itOnly = it.only;

const tester = new RuleTester({
  languageOptions: { parser: tseslint.parser, parserOptions: { ecmaFeatures: { jsx: true } } },
});

tester.run('no-ui-plumbing', noUiPlumbing, {
  valid: [
    {
      name: 'contract components',
      code: 'const v = <Stack><Button onPress={save}>{t("save")}</Button></Stack>;',
    },
    { name: 'fragments', code: 'const v = <><Badge tone="info">x</Badge></>;' },
    { name: 'member expressions', code: 'const v = <Form.Field name="x" />;' },
    {
      name: 'a component of an object',
      code: 'const v = <form.Field name="x">{(field) => <TextField {...bind(field)} />}</form.Field>;',
    },
    {
      name: 'a number format',
      code: "const v = <NumberField formatOptions={{ style: 'currency', currency }} />;",
    },
    {
      name: 'other packages',
      code: "import { z } from 'zod/mini'; import { Button } from '@moderato-dev/ui-contracts/components';",
    },
    { name: 'a testId', code: 'const v = <Card testId="account-card" />;' },
  ],
  invalid: [
    {
      name: 'an HTML element',
      code: 'const v = <div>x</div>;',
      errors: [{ messageId: 'htmlElement', data: { name: 'div' } }],
    },
    {
      name: 'a className',
      code: 'const v = <Card className="mt-4" />;',
      errors: [{ messageId: 'styling', data: { name: 'className' } }],
    },
    {
      name: 'an inline style',
      code: 'const v = <Card style={{ margin: 4 }} />;',
      errors: [{ messageId: 'styling', data: { name: 'style' } }],
    },
    {
      name: 'a stylesheet import',
      code: "import styles from './AccountCard.module.css';",
      errors: [{ messageId: 'stylesheet' }],
    },
    {
      name: 'a stylesheet loaded on demand',
      code: "const load = () => import('./AccountCard.css');",
      errors: [{ messageId: 'stylesheet' }],
    },
    {
      name: 'an HTML element of a library',
      code: 'const v = <motion.div>x</motion.div>;',
      errors: [{ messageId: 'htmlElement', data: { name: 'div' } }],
    },
    {
      name: 'an HTML element without JSX',
      code: "const v = createElement('div'); const w = React.createElement('p');",
      errors: [
        { messageId: 'htmlElement', data: { name: 'div' } },
        { messageId: 'htmlElement', data: { name: 'p' } },
      ],
    },
    {
      name: 'styling props built outside JSX',
      code: "const a = <Card {...{ className: 'mt-4' }} />; const props = { style: { margin: 4 } };",
      errors: [
        { messageId: 'styling', data: { name: 'className' } },
        { messageId: 'styling', data: { name: 'style' } },
      ],
    },
    ...['clsx', '@emotion/react', 'react-aria-components', '@mui/material/Button'].map((name) => ({
      name: `a styling or component library: ${name}`,
      code: `import x from '${name}';`,
      errors: [{ messageId: 'library', data: { name } }],
    })),
  ],
});
