import { TYPE, type MessageFormatElement } from '@formatjs/icu-messageformat-parser';

export type ParameterKind = 'simple' | 'number' | 'date' | 'plural' | 'select';

export interface ParameterInfo {
  name: string;
  kinds: Set<ParameterKind>;
  /** Select keys other than `other`, in order of appearance. */
  selectKeys: string[];
}

const kindOf: Partial<Record<TYPE, ParameterKind>> = {
  [TYPE.argument]: 'simple',
  [TYPE.number]: 'number',
  [TYPE.date]: 'date',
  [TYPE.time]: 'date',
  [TYPE.plural]: 'plural',
  [TYPE.select]: 'select',
};

/** Every placeholder of a parsed message, in order of appearance, with how it is used (a name can be used more than once). */
export function parameterTypes(message: MessageFormatElement[]): Map<string, ParameterInfo> {
  const result = new Map<string, ParameterInfo>();
  const visit = (elements: MessageFormatElement[]): void => {
    for (const element of elements) {
      const kind = kindOf[element.type];
      if (!kind || !('value' in element) || typeof element.value !== 'string') {
        continue;
      }
      let info = result.get(element.value);
      if (!info) {
        info = { name: element.value, kinds: new Set(), selectKeys: [] };
        result.set(element.value, info);
      }
      info.kinds.add(kind);
      if (element.type === TYPE.select || element.type === TYPE.plural) {
        for (const [key, option] of Object.entries(element.options)) {
          if (element.type === TYPE.select && key !== 'other' && !info.selectKeys.includes(key)) {
            info.selectKeys.push(key);
          }
          visit(option.value);
        }
      }
    }
  };
  visit(message);
  return result;
}
