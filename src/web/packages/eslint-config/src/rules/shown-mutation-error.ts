import type { Rule, Scope } from 'eslint';

interface Node {
  type: string;
  parent: Node;
  name?: string;
  key?: Node;
  id?: Node;
  object?: Node;
  property?: Node;
  callee?: Node;
  arguments?: Node[];
  properties?: Node[];
  handler?: Node | null;
  block?: Node;
}

const hooks = new Set(['useApiMutation', 'useMutation']);
const errorMembers = new Set(['error', 'isError', 'failureReason']);

/** `await`ed in the `try` block of a `try`/`catch` of the same function. */
function isCaughtByTry(node: Node): boolean {
  for (let child = node; child.parent.type !== 'Program'; child = child.parent) {
    const parent = child.parent;
    if (parent.type === 'TryStatement' && parent.handler && parent.block === child) {
      return true;
    }
    if (/Function/.test(parent.type)) {
      return false;
    }
  }
  return false;
}

/** The promise of `mutateAsync(...)` gets a rejection handler: `.catch`, `.then(a, b)` or `await` in `try`. */
function isHandled(mutateAsync: Node): boolean {
  let call = mutateAsync.parent;
  if (call.type !== 'CallExpression' || call.callee !== mutateAsync) {
    return false;
  }
  while (call.parent.type === 'MemberExpression' && call.parent.object === call) {
    const method = call.parent.property?.name;
    const next = call.parent.parent;
    if (method === 'catch' || (method === 'then' && next.arguments?.length === 2)) {
      return true;
    }
    call = next;
  }
  return call.parent.type === 'AwaitExpression' && isCaughtByTry(call.parent);
}

/** The mutation's error is read, or the mutation (or its error) is handed to someone who can read it. */
function showsError(id: Node, variables: Scope.Variable[]): boolean {
  if (id.type === 'ObjectPattern') {
    return (id.properties ?? []).some(
      (p) => p.type === 'RestElement' || errorMembers.has(p.key?.name ?? ''),
    );
  }
  return variables.some((variable) =>
    variable.references.some((reference) => {
      if (reference.isWrite()) {
        return false;
      }
      const node = reference.identifier as unknown as Node;
      const { parent } = node;
      return parent.type === 'MemberExpression' && parent.object === node
        ? errorMembers.has(parent.property?.name ?? '')
        : true;
    }),
  );
}

/**
 * "Every failing action shows its server error" (ADR-0055): a mutation's error is rendered
 * (`<FormProblem error={x.error} />`) and no `mutateAsync` promise is left to reject unhandled.
 */
export const shownMutationError: Rule.RuleModule = {
  meta: {
    type: 'problem',
    docs: {
      description: 'A failing mutation shows its server error and leaves no unhandled rejection.',
    },
    schema: [],
    messages: {
      hiddenError:
        "A failure of '{{name}}' is invisible: render <FormProblem error=... /> with its 'error'.",
      unhandledRejection:
        "'mutateAsync' rejects unhandled on a failure: use 'mutate(variables, { onSuccess })', or catch it.",
    },
  },
  create(context) {
    const report = (node: Node, messageId: string, name?: string) => {
      context.report({
        node: node as unknown as Rule.Node,
        messageId,
        ...(name === undefined ? {} : { data: { name } }),
      });
    };
    return {
      'MemberExpression[property.name="mutateAsync"]': (rule: Rule.Node) => {
        const node = rule as unknown as Node;
        if (!isHandled(node)) {
          report(node, 'unhandledRejection');
        }
      },
      'CallExpression[callee.name="mutateAsync"]': (rule: Rule.Node) => {
        const node = (rule as unknown as Node).callee as Node;
        if (!isHandled(node)) {
          report(node, 'unhandledRejection');
        }
      },
      VariableDeclarator: (node) => {
        const declarator = node as unknown as Node & { init?: Node | null };
        const hook = declarator.init?.callee?.name;
        const id = declarator.id;
        if (!id || !hook || !hooks.has(hook)) {
          return;
        }
        if (!showsError(id, context.sourceCode.getDeclaredVariables(node))) {
          report(declarator, 'hiddenError', id.name ?? hook);
        }
      },
    };
  },
};
