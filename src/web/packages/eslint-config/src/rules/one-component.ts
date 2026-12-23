import type { Rule } from 'eslint';

interface Node {
  type: string;
  id?: { name?: string } | null;
  name?: string;
  declaration?: Node | null;
  declarations?: Node[];
  init?: Node | null;
  callee?: Node;
  property?: Node;
  arguments?: Node[];
  superClass?: Node | null;
}

const wrappers = new Set(['memo', 'forwardRef']);
const baseClasses = new Set(['Component', 'PureComponent']);

/** `memo` of `memo(...)` and of `React.memo(...)`. */
const lastName = (node: Node | null | undefined) => node?.property?.name ?? node?.name ?? '';

/** A function, a React class, or one of them in `memo`/`forwardRef`; the name decides the rest. */
function isComponent(node: Node): boolean {
  switch (node.type) {
    case 'FunctionDeclaration':
    case 'FunctionExpression':
    case 'ArrowFunctionExpression':
      return true;
    case 'ClassDeclaration':
      return baseClasses.has(lastName(node.superClass));
    case 'CallExpression': {
      const inner = node.arguments?.[0];
      return wrappers.has(lastName(node.callee)) && inner !== undefined && isComponent(inner);
    }
    default:
      return false;
  }
}

/** The components of one module-level statement, by name. */
function componentsOf(statement: Node): { name: string; node: Node }[] {
  if (statement.type === 'ExportNamedDeclaration' && statement.declaration) {
    return componentsOf(statement.declaration);
  }
  if (statement.type === 'ExportDefaultDeclaration' && statement.declaration) {
    const node = statement.declaration;
    return isComponent(node) ? named(node.id?.name ?? 'default', node) : [];
  }
  if (statement.type === 'VariableDeclaration') {
    return (statement.declarations ?? []).flatMap((d) =>
      d.init && isComponent(d.init) ? named(d.id?.name, d) : [],
    );
  }
  return isComponent(statement) ? named(statement.id?.name, statement) : [];
}

const named = (name: string | undefined, node: Node) =>
  name !== undefined && (name === 'default' || /^[A-Z]/.test(name)) ? [{ name, node }] : [];

/**
 * "One component per file, named by its UI kind" (`OrderPage`, `RefundDialog`): the forms, dialogs and sections of a
 * page are files beside it. A component is a module-level function with a capitalised name, or a React class.
 */
export const oneComponent: Rule.RuleModule = {
  meta: {
    type: 'suggestion',
    docs: { description: 'A file holds one component.' },
    schema: [],
    messages: {
      secondComponent:
        "One component per file: move '{{name}}' to its own file, named by its UI kind (…Form, …Dialog, …Section).",
    },
  },
  create(context) {
    return {
      Program: (program) => {
        const statements = program.body as unknown as Node[];
        for (const { name, node } of statements.flatMap(componentsOf).slice(1)) {
          context.report({
            node: node as unknown as Rule.Node,
            messageId: 'secondComponent',
            data: { name },
          });
        }
      },
    };
  },
};
