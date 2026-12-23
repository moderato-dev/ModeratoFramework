import { dirname, relative, resolve, isAbsolute } from 'node:path';
import type { Rule } from 'eslint';

export interface FeatureBoundariesOptions {
  /** Name of the package being linted (its own public surface may be imported). */
  packageName: string;
  /** Absolute root of the package; relative imports may not leave it. */
  packageRoot: string;
  /** Tests and stories render through a real adapter. Default false. */
  allowAdapters?: boolean;
}

const featurePackage = /^(@[^/]+\/)?features-[^/]+$/;
// `ui-contracts` and the contract packages of UI modules (`ui-<topic>-contracts`) are no adapters.
const adapterPackage = /^(@[^/]+\/)?ui-(?!([^/]+-)?contracts$)[^/]+$/;

/** `@scope/name/sub/path` → `{ name: '@scope/name', subpath: 'sub/path' }`. */
export function splitSpecifier(specifier: string): { name: string; subpath: string } {
  const parts = specifier.split('/');
  const size = specifier.startsWith('@') ? 2 : 1;
  return { name: parts.slice(0, size).join('/'), subpath: parts.slice(size).join('/') };
}

/**
 * "Features never import each other; only ui-contracts, shell, shared utils. Public surface = index.ts."
 * Applies to every file of a `features-*` package.
 */
export const featureBoundaries: Rule.RuleModule = {
  meta: {
    type: 'problem',
    docs: {
      description:
        'Feature packages import only ui-contracts, the shell and shared packages, through their public surface.',
    },
    schema: [
      {
        type: 'object',
        properties: {
          packageName: { type: 'string' },
          packageRoot: { type: 'string' },
          allowAdapters: { type: 'boolean' },
        },
        required: ['packageName', 'packageRoot'],
        additionalProperties: false,
      },
    ],
    messages: {
      otherFeature:
        "Features never import each other ('{{name}}'). Share through ui-contracts, the shell or a shared package, or compose in the app.",
      adapter:
        "Features import components from '@moderato-dev/ui-contracts/components', never from an adapter ('{{name}}').",
      deepImport: "Import '{{name}}' through its public surface (package entry), not its files.",
      outsidePackage:
        "Relative import '{{source}}' leaves the package; import the other package by name.",
    },
  },
  create(context) {
    const [options] = context.options as [FeatureBoundariesOptions];
    const check = (node: Rule.Node, source: unknown): void => {
      if (typeof source !== 'string') {
        return;
      }
      if (source.startsWith('.')) {
        const target = resolve(dirname(context.filename), source);
        const fromRoot = relative(options.packageRoot, target);
        if (fromRoot.startsWith('..') || isAbsolute(fromRoot)) {
          context.report({ node, messageId: 'outsidePackage', data: { source } });
        }
        return;
      }
      const { name, subpath } = splitSpecifier(source);
      if (name === options.packageName) {
        return;
      }
      if (featurePackage.test(name)) {
        context.report({ node, messageId: 'otherFeature', data: { name } });
      } else if (adapterPackage.test(name)) {
        if (options.allowAdapters !== true) {
          context.report({ node, messageId: 'adapter', data: { name } });
        }
      } else if (/(^|\/)(src|dist|lib)(\/|$)/.test(subpath)) {
        context.report({ node, messageId: 'deepImport', data: { name } });
      }
    };
    return {
      ImportDeclaration: (node) => {
        check(node, node.source.value);
      },
      ExportNamedDeclaration: (node) => {
        if (node.source) {
          check(node, node.source.value);
        }
      },
      ExportAllDeclaration: (node) => {
        check(node, node.source.value);
      },
      ImportExpression: (node) => {
        if (node.source.type === 'Literal') {
          check(node, node.source.value);
        }
      },
    };
  },
};
