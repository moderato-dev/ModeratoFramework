import type { IcuMessage } from './ast.js';

export type ParameterKind = 'simple' | 'number' | 'date' | 'plural' | 'select';

export interface ParameterInfo {
  name: string;
  kinds: Set<ParameterKind>;
  /** Select keys other than `other`, in order of appearance. */
  selectKeys: string[];
}

/** Every placeholder of a message with how it is used (a name can be used more than once). */
export function parameterTypes(message: IcuMessage): Map<string, ParameterInfo> {
  const result = new Map<string, ParameterInfo>();
  const info = (name: string): ParameterInfo => {
    let entry = result.get(name);
    if (!entry) {
      entry = { name, kinds: new Set(), selectKeys: [] };
      result.set(name, entry);
    }
    return entry;
  };
  const visit = (m: IcuMessage): void => {
    for (const node of m.nodes) {
      if (node.kind === 'argument') {
        info(node.name).kinds.add(node.type === 'time' ? 'date' : node.type);
      } else if (node.kind === 'plural') {
        info(node.name).kinds.add('plural');
        node.cases.forEach((c) => {
          visit(c.message);
        });
        visit(node.other);
      } else if (node.kind === 'select') {
        const entry = info(node.name);
        entry.kinds.add('select');
        for (const c of node.cases) {
          if (!entry.selectKeys.includes(c.key)) entry.selectKeys.push(c.key);
          visit(c.message);
        }
        visit(node.other);
      }
    }
  };
  visit(message);
  return result;
}
