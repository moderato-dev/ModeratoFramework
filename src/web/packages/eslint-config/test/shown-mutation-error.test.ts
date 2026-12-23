import { join } from 'node:path';
import { ESLint, RuleTester } from 'eslint';
import tseslint from 'typescript-eslint';
import { describe, expect, it } from 'vitest';
import { moderato } from '../src/index.js';
import { shownMutationError } from '../src/rules/shown-mutation-error.js';

RuleTester.describe = describe;
RuleTester.it = it;
RuleTester.itOnly = it.only;

const tester = new RuleTester({
  languageOptions: { parser: tseslint.parser, parserOptions: { ecmaFeatures: { jsx: true } } },
});

const component = (body: string) => `function C() { ${body} }`;
const save = 'const save = useApiMutation(m, {});';
const shown = 'return <FormProblem error={save.error} />;';

tester.run('shown-mutation-error', shownMutationError, {
  valid: [
    { name: 'mutate with the error shown', code: component(`${save} save.mutate({}); ${shown}`) },
    { name: 'isError read', code: component(`${save} return save.isError;`) },
    { name: 'error destructured', code: component('const { mutate, error } = useMutation(o);') },
    { name: 'the whole mutation handed on', code: component(`${save} return <X m={save} />;`) },
    { name: 'the mutation returned by a hook', code: component('return useApiMutation(m);') },
    { name: 'catch', code: component(`${save} void save.mutateAsync({}).catch(f); ${shown}`) },
    {
      name: 'then with a rejection',
      code: component(`${save} save.mutateAsync({}).then(a, b); ${shown}`),
    },
    {
      name: 'awaited in try/catch',
      code: `async function f() { ${save} try { await save.mutateAsync({}); } catch { g(save.error); } }`,
    },
    { name: 'another hook', code: component('const q = useQuery(o); return q.data;') },
  ],
  invalid: [
    {
      name: 'mutate and no error shown',
      code: component(`${save} save.mutate({}); return save.isPending;`),
      errors: [{ messageId: 'hiddenError', data: { name: 'save' } }],
    },
    {
      name: 'destructured without the error',
      code: component('const { mutate } = useMutation(o);'),
      errors: [{ messageId: 'hiddenError', data: { name: 'useMutation' } }],
    },
    {
      name: 'void mutateAsync',
      code: component(`${save} void save.mutateAsync({}); ${shown}`),
      errors: [{ messageId: 'unhandledRejection' }],
    },
    {
      name: 'then without a rejection handler',
      code: component(`${save} void save.mutateAsync({}).then(close); ${shown}`),
      errors: [{ messageId: 'unhandledRejection' }],
    },
    {
      name: 'awaited without a catch',
      code: `async function f() { ${save} await save.mutateAsync({}); g(save.error); }`,
      errors: [{ messageId: 'unhandledRejection' }],
    },
    {
      name: 'returned to an event handler',
      code: component(`${save} return <B onPress={() => save.mutateAsync({})} e={save.error} />;`),
      errors: [{ messageId: 'unhandledRejection' }],
    },
    {
      name: 'destructured mutateAsync',
      code: component('const { mutateAsync, error } = useMutation(o); void mutateAsync({});'),
      errors: [{ messageId: 'unhandledRejection' }],
    },
  ],
});

describe('The shared config', () => {
  it.each(['library', 'feature', 'app'] as const)('checks a %s', async (role) => {
    const cwd = join(import.meta.dirname, 'fixtures/features-accounts');
    const overrideConfig = moderato({ tsconfigRootDir: cwd, role });
    const eslint = new ESLint({ cwd, overrideConfigFile: true, overrideConfig });
    const config = (await eslint.calculateConfigForFile('src/Page.tsx')) as {
      rules: Record<string, unknown[]>;
    };
    expect(config.rules['moderato/shown-mutation-error']?.[0]).toBe(2);
  });
});
