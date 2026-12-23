import { dirname, relative } from 'node:path';
import { normalizePath } from 'vite';
import type { Binding, BoundContract, Implementation } from './binding.js';

export const lazyPrefix = 'moderato-ui-lazy:';

const quoted = (text: string) => JSON.stringify(text);

/** The module that `<contract package>/components` resolves to. */
export function componentsModule(
  { components }: BoundContract,
  { missing }: Binding,
  lazy: readonly string[],
): string {
  const lines = components.map(({ name, implementation }) => {
    if (!implementation) {
      return `export const ${name} = /*#__PURE__*/ missingComponent(${quoted(missing.get(name) ?? '')});`;
    }
    return lazy.includes(name)
      ? `export const ${name} = /*#__PURE__*/ lazyComponent(() => import(${quoted(lazyPrefix + name)}));`
      : `export { ${name} } from ${quoted(implementation.specifier)};`;
  });
  return [
    `import { lazyComponent, missingComponent } from '@moderato-dev/ui-contracts';`,
    ...lines,
  ].join('\n');
}

/** The chunk of one lazy component. */
export function lazyModule(name: string, { contracts }: Binding): string {
  const component = contracts.flatMap((c) => c.components).find((c) => c.name === name);
  return `export { ${name} as default } from ${quoted(component?.implementation?.specifier ?? '')};`;
}

const singleQuoted = (text: string) => `'${text.replace(/['\\]/g, '\\$&')}'`;
const union = (names: readonly string[]) =>
  names.length === 0 ? 'never' : names.map(singleQuoted).join(' | ');

/** What `tsc` checks: every contract has an implementation, with the props of the contract. */
export function typesFile(file: string, { contracts, sets, replaced, missing }: Binding): string {
  const pathOf = ({ isOwn, specifier }: Implementation) => {
    if (!isOwn) {
      return specifier;
    }
    const path = normalizePath(relative(dirname(file), specifier)).replace(/\.[jt]sx?$/, '.js');
    return path.startsWith('.') ? path : `./${path}`;
  };
  const importLines = (prefix: string, specifiers: string[]) =>
    specifiers.map(
      (specifier, i) => `import type * as ${prefix}${i + 1} from ${singleQuoted(specifier)};`,
    );
  const all = (prefix: string, items: unknown[]) =>
    items.map((_, i) => `typeof ${prefix}${i + 1}`).join(' & ') || 'object';
  const replacements = replaced.map(
    ({ name }, i) => `  ${name}: (typeof Replacement${i + 1})['${name}'];\n`,
  );
  return [
    '// Written by moderatoUi() of vite.config.ts: the type check of the component binding. Do not edit.',
    ...importLines(
      'Contracts',
      contracts.map((c) => `${c.name}/components`),
    ),
    ...importLines('Set', sets.map(pathOf)),
    ...importLines(
      'Replacement',
      replaced.map((r) => pathOf(r.implementation)),
    ),
    '',
    'type Fits<Contracts, Bound extends Contracts> = Bound;',
    `type Needed = Omit<${all('Contracts', contracts)}, ${union([...missing.keys()])}>;`,
    `type Combined = Omit<${all('Set', sets)}, ${union(replaced.map((r) => r.name))}>;`,
    `type Replaced = {\n${replacements.join('')}};`,
    'export type Binding = Fits<Needed, Combined & Replaced>;',
    ...(missing.size > 0 ? ['', 'type NotMissing<Message extends never> = Message;'] : []),
    ...[...missing].map(
      ([name, message]) => `export type Missing${name} = NotMissing<${singleQuoted(message)}>;`,
    ),
    '',
  ].join('\n');
}
