import type { Rule } from 'eslint';

interface Node {
  type: string;
  name?: string;
  value?: unknown;
  key?: Node;
  property?: Node;
  callee?: Node;
  arguments?: Node[];
  properties?: Node[];
}

const textQueries =
  /^((get|query|find)(All)?By(Text|LabelText|PlaceholderText|AltText|Title|DisplayValue)|getBy(Label|Placeholder))$/;
const roleQueries = /^(get|query|find)(All)?ByRole$/;

/** Their accessible name is their content: the data of a row, not a translated text. */
const dataRoles = new Set(['rowheader', 'gridcell', 'cell']);

const hasName = (options: Node | undefined) =>
  options?.properties?.some((p) => p.key?.name === 'name' || p.key?.value === 'name') ?? false;

/**
 * "Tests find elements by test id, not by translated text": a changed text or translation must not break a test. Role
 * without a name is for structure (`grid`, `alert`), role with a name for data in a table. For Testing Library and Playwright.
 */
export const testIdQuery: Rule.RuleModule = {
  meta: {
    type: 'suggestion',
    docs: { description: 'Tests of features and apps select by test id, not by translated text.' },
    schema: [],
    messages: {
      textQuery:
        "'{{name}}' selects by translated text: give the element a 'testId' and use 'getByTestId'; assert the text with 'toHaveTextContent'.",
      nameQuery:
        "The name of a '{{role}}' is translated text: use 'getByTestId' (a name is for data: rowheader, gridcell, cell).",
    },
  },
  create(context) {
    return {
      CallExpression: (rule: Rule.Node) => {
        const call = rule as unknown as Node;
        const query = call.callee?.property?.name ?? call.callee?.name ?? '';
        if (textQueries.test(query)) {
          context.report({ node: rule, messageId: 'textQuery', data: { name: query } });
          return;
        }
        const [role, options] = call.arguments ?? [];
        if (!roleQueries.test(query) || !hasName(options) || dataRoles.has(String(role?.value))) {
          return;
        }
        const name = typeof role?.value === 'string' ? role.value : (role?.name ?? 'role');
        context.report({ node: rule, messageId: 'nameQuery', data: { role: name } });
      },
    };
  },
};
