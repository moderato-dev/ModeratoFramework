import { join } from 'node:path';
import { ESLint, RuleTester } from 'eslint';
import tseslint from 'typescript-eslint';
import { describe, expect, it } from 'vitest';
import { moderato, type ModeratoRole } from '../src/index.js';
import { testIdQuery } from '../src/rules/test-id-query.js';

RuleTester.describe = describe;
RuleTester.it = it;
RuleTester.itOnly = it.only;

const tester = new RuleTester({ languageOptions: { parser: tseslint.parser } });
const byText = (name: string) => [{ messageId: 'textQuery' as const, data: { name } }];
const byName = (role: string) => [{ messageId: 'nameQuery' as const, data: { role } }];

tester.run('test-id-query', testIdQuery, {
  valid: [
    { name: 'a test id', code: "screen.getByTestId('save');" },
    { name: 'a role', code: "screen.findByRole('alert');" },
    { name: 'a role with its level', code: "screen.getByRole('heading', { level: 1 });" },
    { name: 'data in a row', code: "screen.getByRole('rowheader', { name: 'Ada' });" },
    { name: 'data in a cell', code: "within(row).getByRole('gridcell', { name: '€30.00' });" },
    { name: 'Playwright: a state', code: "page.getByRole('checkbox', { disabled: false });" },
    { name: 'an assertion on text', code: "expect(alert).toHaveTextContent('Saved');" },
    { name: 'a function of the app', code: "orders.findByCustomer('Ada');" },
  ],
  invalid: [
    { name: 'text', code: "screen.getByText('Saved');", errors: byText('getByText') },
    { name: 'all by text', code: 'screen.findAllByText(/x/);', errors: byText('findAllByText') },
    {
      name: 'a label',
      code: "within(form).queryByLabelText('Name');",
      errors: byText('queryByLabelText'),
    },
    {
      name: 'a placeholder',
      code: "getByPlaceholderText('Search');",
      errors: byText('getByPlaceholderText'),
    },
    { name: 'Playwright: a label', code: "page.getByLabel('Name');", errors: byText('getByLabel') },
    {
      name: 'the name of a button',
      code: "screen.getByRole('button', { name: 'Save' });",
      errors: byName('button'),
    },
    {
      name: 'the name of a heading, with its level',
      code: "screen.getByRole('heading', { level: 1, name: 'Orders' });",
      errors: byName('heading'),
    },
    {
      name: 'a name in a variable',
      code: "screen.queryByRole('button', { name });",
      errors: byName('button'),
    },
    {
      name: 'a role in a variable',
      code: "screen.getByRole(role, { name: 'Save' });",
      errors: byName('role'),
    },
  ],
});

describe('The shared config', () => {
  const cwd = join(import.meta.dirname, 'fixtures/features-accounts');
  const levelOf = async (role: ModeratoRole, file: string) => {
    const overrideConfig = moderato({ tsconfigRootDir: cwd, role });
    const eslint = new ESLint({ cwd, overrideConfigFile: true, overrideConfig });
    const config = (await eslint.calculateConfigForFile(file)) as {
      rules: Record<string, unknown[]>;
    };
    return config.rules['moderato/test-id-query']?.[0];
  };

  it.each([
    ['feature', 'src/pages/Page.test.tsx'],
    ['feature', 'test/app.tsx'],
    ['app', 'test/app.test.tsx'],
    ['e2e', 'tests/orders/pages/OrdersPage.ts'],
  ] as const)('checks the tests of a %s: %s', async (role, file) => {
    expect(await levelOf(role, file)).toBe(2);
  });

  it.each(['library', 'ui-adapter'] as const)(
    'leaves a %s alone: its tests check labels and names themselves',
    async (role) => {
      expect(await levelOf(role, 'src/Button.test.tsx')).toBeUndefined();
    },
  );
});
