import type { TemplateFieldOption } from '@moderato-dev/ui-markdown-contracts';
import type { MailTextField } from '../api/generated/mail-templates/index.js';

const loop = /\{%-?\s*for\s+(\w+)\s+in\s+([\w.]+)/g;

const isList = (field: MailTextField) => field.type.startsWith('list of ');

const childrenOf = (field: MailTextField): MailTextField[] =>
  field.fields.map((child) => ({ ...child, name: `${field.name}.${child.name}` }));

function find(fields: readonly MailTextField[], name: string): MailTextField | undefined {
  for (const field of fields) {
    if (field.name === name) {
      return field;
    }
    if (!isList(field) && name.startsWith(`${field.name}.`)) {
      return find(childrenOf(field), name);
    }
  }
  return undefined;
}

function loopOver(list: MailTextField): string {
  const child = list.fields.find((field) => field.fields.length === 0 && !isList(field));
  const item = child ? `item.${child.name}` : 'item';
  return `{% for item in ${list.name} %}\n- {{ ${item} }}\n{% endfor %}`;
}

function optionsOf(field: MailTextField): TemplateFieldOption[] {
  if (isList(field)) {
    return [{ name: field.name, description: field.type, text: loopOver(field) }];
  }
  return field.fields.length > 0
    ? childrenOf(field).flatMap(optionsOf)
    : [{ name: field.name, description: field.type }];
}

/** What the editor offers: every value of the mail, a loop for a list, and the item of each loop in the text. */
export function fieldOptions(
  fields: readonly MailTextField[],
  text: string,
): TemplateFieldOption[] {
  const known = [...fields];
  for (const [, item = '', listName = ''] of text.matchAll(loop)) {
    const list = find(known, listName);
    if (list && isList(list) && !known.some((field) => field.name === item)) {
      known.unshift({ name: item, type: list.type.slice('list of '.length), fields: list.fields });
    }
  }
  return known.flatMap(optionsOf);
}
