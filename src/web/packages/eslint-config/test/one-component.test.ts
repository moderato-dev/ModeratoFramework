import { join } from 'node:path';
import { ESLint, RuleTester } from 'eslint';
import tseslint from 'typescript-eslint';
import { describe, expect, it } from 'vitest';
import { moderato } from '../src/index.js';
import { oneComponent } from '../src/rules/one-component.js';

RuleTester.describe = describe;
RuleTester.it = it;
RuleTester.itOnly = it.only;

const tester = new RuleTester({
  languageOptions: { parser: tseslint.parser, parserOptions: { ecmaFeatures: { jsx: true } } },
});

const page = 'export function OrdersPage() { return <Stack />; }';
const second = [{ messageId: 'secondComponent' as const, data: { name: 'OrderForm' } }];

tester.run('one-component', oneComponent, {
  valid: [
    { name: 'one component', code: page },
    { name: 'a component with a hook', code: `${page} function useOrders() { return 1; }` },
    { name: 'a component with a helper', code: `${page} const total = (o) => o.total;` },
    { name: 'a render function inside it', code: 'const P = () => { const Cell = () => <A />; };' },
    { name: 'a constant and a context', code: `const Context = createContext(null); ${page}` },
    { name: 'a type of the same shape', code: `type OrderForm = () => string; ${page}` },
    { name: 'overloads', code: 'function P(a: string); function P(a: number) { return <A />; }' },
    { name: 'a class that is no component', code: `class OrderError extends Error {} ${page}` },
  ],
  invalid: [
    { name: 'a function', code: `${page} function OrderForm() { return null; }`, errors: second },
    { name: 'an arrow', code: `${page} const OrderForm = () => <Form />;`, errors: second },
    { name: 'exported', code: `${page} export const OrderForm = () => <A />;`, errors: second },
    { name: 'memo', code: `${page} const OrderForm = memo(() => <Form />);`, errors: second },
    {
      name: 'React.memo around forwardRef',
      code: `${page} const OrderForm = React.memo(React.forwardRef(function F() { return <A />; }));`,
      errors: second,
    },
    {
      name: 'a class',
      code: `${page} class OrderForm extends React.Component {}`,
      errors: second,
    },
    {
      name: 'a default export without a name',
      code: `${page} export default () => <Form />;`,
      errors: [{ messageId: 'secondComponent', data: { name: 'default' } }],
    },
    {
      name: 'every component after the first',
      code: `${page} const OrderForm = () => <A />; const OrderDialog = () => <B />;`,
      errors: [...second, { messageId: 'secondComponent', data: { name: 'OrderDialog' } }],
    },
  ],
});

describe('The shared config', () => {
  const cwd = join(import.meta.dirname, 'fixtures/features-accounts');
  const levelOf = async (role: 'library' | 'feature' | 'ui-adapter' | 'app', file: string) => {
    const overrideConfig = moderato({ tsconfigRootDir: cwd, role });
    const eslint = new ESLint({ cwd, overrideConfigFile: true, overrideConfig });
    const config = (await eslint.calculateConfigForFile(file)) as {
      rules: Record<string, unknown[]>;
    };
    return config.rules['moderato/one-component']?.[0];
  };

  it.each(['library', 'feature', 'ui-adapter', 'app'] as const)('checks a %s', async (role) => {
    expect(await levelOf(role, 'src/Page.tsx')).toBe(2);
  });

  it('allows small components beside a test or story', async () => {
    expect(await levelOf('feature', 'src/Page.test.tsx')).toBeUndefined();
    expect(await levelOf('feature', 'src/Page.stories.tsx')).toBeUndefined();
    expect(await levelOf('feature', 'test/app.tsx')).toBeUndefined();
  });
});
