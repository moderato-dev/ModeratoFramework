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
  ],
});
