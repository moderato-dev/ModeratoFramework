import type { Rule } from 'eslint';

type NodeOf<T extends Rule.Node['type']> = Extract<Rule.Node, { type: T }>;

interface JsxName {
  type: string;
  name?: string;
  property?: { name: string };
}
interface JsxOpeningElement {
  name: JsxName;
}
interface JsxAttribute {
  name: JsxName;
}

const stylesheet = /\.(css|scss|sass|less)(\?.*)?$/;

const stylingLibraries = [
  /^(clsx|classnames|tailwind-merge|tailwind-variants|class-variance-authority|styled-components|styled-jsx|goober)$/,
  /^(@emotion|@linaria|@stitches|@vanilla-extract|@pandacss|@stylexjs)\//,
];
const componentLibraries = [
  /^(react-aria|react-aria-components|react-stately|radix-ui|antd|react-bootstrap|motion|framer-motion)$/,
  /^(@react-aria|@radix-ui|@headlessui|@base-ui|@mui|@mantine|@chakra-ui|@fluentui)\//,
];

const packageOf = (source: string): string =>
  source.startsWith('@') ? source : (source.split('/')[0] ?? source);

/**
 * "Business components: no HTML/CSS/UI plumbing." Business code composes ui-contracts components;
 * markup, class names, inline styles, stylesheets and UI libraries belong in the UI adapter.
 */
export const noUiPlumbing: Rule.RuleModule = {
  meta: {
    type: 'problem',
    docs: {
      description:
        'Business components compose ui-contracts components: no HTML elements, class names, styles, stylesheets or UI libraries.',
    },
    schema: [],
    messages: {
      htmlElement:
        'Business components render ui-contracts components, not HTML (<{{name}}>). Add or extend a contract instead.',
      styling:
        "Business components do not style ('{{name}}'). Use component props (tone, size, layout primitives).",
      stylesheet: 'Business components import no stylesheets; styling lives in the UI adapter.',
      library:
        "Business components import no styling or component library ('{{name}}'). Use a ui-contracts component; a new one gets a contract and an implementation in the UI adapter.",
    },
  },
  create(context) {
    const checkSource = (
      node: Rule.Node,
      source: NodeOf<'ImportExpression'>['source'] | null | undefined,
    ): void => {
      if (source?.type !== 'Literal' || typeof source.value !== 'string') {
        return;
      }
      const { value } = source;
      if (stylesheet.test(value)) {
        context.report({ node, messageId: 'stylesheet' });
      } else if (
        [...stylingLibraries, ...componentLibraries].some((library) =>
          library.test(packageOf(value)),
        )
      ) {
        context.report({ node, messageId: 'library', data: { name: value } });
      }
    };
    return {
      JSXOpeningElement: (node: Rule.Node) => {
        const { name } = node as unknown as JsxOpeningElement;
        // `<div>`, and `<motion.div>` of an animation or styling library.
        const element = name.type === 'JSXMemberExpression' ? name.property?.name : name.name;
        if (element && /^[a-z]/.test(element)) {
          context.report({ node, messageId: 'htmlElement', data: { name: element } });
        }
      },
      JSXAttribute: (node: Rule.Node) => {
        const { name } = node as unknown as JsxAttribute;
        if (name.type === 'JSXIdentifier' && (name.name === 'className' || name.name === 'style')) {
          context.report({ node, messageId: 'styling', data: { name: name.name } });
        }
      },
      // Props built outside JSX: `{ className: … }`, `{ style: { … } }` (`style: 'currency'` is a number format).
      Property: (node: NodeOf<'Property'>) => {
        if (
          node.computed ||
          node.key.type !== 'Identifier' ||
          node.parent.type === 'ObjectPattern'
        ) {
          return;
        }
        const { name } = node.key;
        if (name === 'className' || (name === 'style' && node.value.type === 'ObjectExpression')) {
          context.report({ node, messageId: 'styling', data: { name } });
        }
      },
      CallExpression: (node: NodeOf<'CallExpression'>) => {
        const { callee } = node;
        const called = callee.type === 'MemberExpression' ? callee.property : callee;
        const [element] = node.arguments;
        if (
          called.type === 'Identifier' &&
          called.name === 'createElement' &&
          element?.type === 'Literal' &&
          typeof element.value === 'string'
        ) {
          context.report({ node, messageId: 'htmlElement', data: { name: element.value } });
        }
      },
      ImportDeclaration: (node) => {
        checkSource(node, node.source);
      },
      ExportNamedDeclaration: (node) => {
        checkSource(node, node.source);
      },
      ExportAllDeclaration: (node) => {
        checkSource(node, node.source);
      },
      ImportExpression: (node) => {
        checkSource(node, node.source);
      },
    };
  },
};
