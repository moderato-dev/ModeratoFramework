import type { Rule } from 'eslint';

interface JsxName {
  type: string;
  name?: string;
}
interface JsxOpeningElement {
  name: JsxName;
}
interface JsxAttribute {
  name: JsxName;
}

/**
 * "Business components: no HTML/CSS/UI plumbing." Business code composes ui-contracts components;
 * markup, class names, inline styles and stylesheets belong in the UI adapter.
 */
export const noUiPlumbing: Rule.RuleModule = {
  meta: {
    type: 'problem',
    docs: {
      description:
        'Business components compose ui-contracts components: no HTML elements, class names, styles or stylesheets.',
    },
    schema: [],
    messages: {
      htmlElement:
        'Business components render ui-contracts components, not HTML (<{{name}}>). Add or extend a contract instead.',
      styling:
        "Business components do not style ('{{name}}'). Use component props (tone, size, layout primitives).",
      stylesheet: 'Business components import no stylesheets; styling lives in the UI adapter.',
    },
  },
  create(context) {
    return {
      JSXOpeningElement: (node: Rule.Node) => {
        const { name } = node as unknown as JsxOpeningElement;
        if (name.type === 'JSXIdentifier' && name.name && /^[a-z]/.test(name.name)) {
          context.report({ node, messageId: 'htmlElement', data: { name: name.name } });
        }
      },
      JSXAttribute: (node: Rule.Node) => {
        const { name } = node as unknown as JsxAttribute;
        if (name.type === 'JSXIdentifier' && (name.name === 'className' || name.name === 'style')) {
          context.report({ node, messageId: 'styling', data: { name: name.name } });
        }
      },
      ImportDeclaration: (node) => {
        const source = node.source.value;
        if (typeof source === 'string' && /\.(css|scss|sass|less)(\?.*)?$/.test(source)) {
          context.report({ node, messageId: 'stylesheet' });
        }
      },
    };
  },
};
