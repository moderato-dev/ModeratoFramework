import type { TemplateFieldOption } from '@moderato-dev/ui-markdown-contracts';

/** The place in the text where a field is being typed. */
export interface Completion {
  kind: 'output' | 'tag';
  /** What the user typed of the name. */
  query: string;
  /** Start and end of what the chosen field replaces. */
  from: number;
  to: number;
}

const output = /\{\{\s*([\w.]*)$/;
const tag = /\{%-?\s*(?:if|elsif|unless|for\s+\w+\s+in)\s+(?:[^%]*\s)?([\w.]*)$/;

/** What is being typed left of the cursor, or null when that is not a field. */
export function completionAt(text: string, cursor: number): Completion | null {
  const before = text.slice(0, cursor);
  const inOutput = output.exec(before);
  if (inOutput) {
    const rest = /^[\w.]*\s*\}\}/.exec(text.slice(cursor));
    return {
      kind: 'output',
      query: inOutput[1] ?? '',
      from: inOutput.index,
      to: cursor + (rest?.[0].length ?? 0),
    };
  }
  const inTag = tag.exec(before);
  if (!inTag) {
    return null;
  }
  const query = inTag[1] ?? '';
  return { kind: 'tag', query, from: cursor - query.length, to: cursor };
}

/** The fields with the typed text in the name; names that start with it first. */
export function matching(
  fields: readonly TemplateFieldOption[],
  query: string,
): TemplateFieldOption[] {
  const typed = query.toLowerCase();
  const starts = (field: TemplateFieldOption) => field.name.toLowerCase().startsWith(typed);
  const found = fields.filter((field) => field.name.toLowerCase().includes(typed));
  return [...found.filter(starts), ...found.filter((field) => !starts(field))];
}

export interface Edit {
  value: string;
  cursor: number;
}

export function replace(text: string, from: number, to: number, inserted: string): Edit {
  return {
    value: text.slice(0, from) + inserted + text.slice(to),
    cursor: from + inserted.length,
  };
}

export function insertField(text: string, at: Completion, field: TemplateFieldOption): Edit {
  const inserted = at.kind === 'tag' ? field.name : (field.text ?? `{{ ${field.name} }}`);
  return replace(text, at.from, at.to, inserted);
}

/** Puts the block on lines of its own, with an empty line around it. */
export function insertBlock(text: string, from: number, to: number, block: string): Edit {
  const before = text.slice(0, from).trimEnd();
  const after = text.slice(to).trimStart();
  const start = before ? `${before}\n\n` : '';
  const value = `${start}${block}\n${after ? `\n${after}` : ''}`;
  return { value, cursor: start.length + block.length };
}
