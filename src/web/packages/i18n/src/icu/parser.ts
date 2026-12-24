import { parse, TYPE, type MessageFormatElement } from '@formatjs/icu-messageformat-parser';

export type { MessageFormatElement };

export type ParseResult =
  | { message: MessageFormatElement[]; error?: undefined }
  | { message?: undefined; error: { position: number; reason: string } };

// Position of an unquoted `}`; quoting as in FormatJS: an apostrophe quotes before `{`, `}`, `<` or `>`.
function unquotedBrace(text: string): number {
  let isQuoted = false;
  for (let i = 0; i < text.length; i++) {
    const next = text[i + 1] ?? '';
    if (text[i] === "'") {
      if (next === "'") {
        i++;
      } else if (isQuoted) {
        isQuoted = false;
      } else if (next !== '' && '{}<>'.includes(next)) {
        isQuoted = true;
      }
    } else if (text[i] === '}' && !isQuoted) {
      return i;
    }
  }
  return -1;
}

// FormatJS shows a lone `}` as text; ICU and the backend reject it.
function loneBrace(pattern: string, message: MessageFormatElement[]): number | undefined {
  for (const { type, location } of message) {
    if (type !== TYPE.literal || !location) {
      continue;
    }
    const index = unquotedBrace(pattern.slice(location.start.offset, location.end.offset));
    if (index >= 0) {
      return location.start.offset + index;
    }
  }
  return undefined;
}

/** Parses an ICU message with the FormatJS parser, as `formatIcu` does: tags are literal text. Also rejects a lone `}`. */
export function parseIcu(pattern: string): ParseResult {
  try {
    const message = parse(pattern, { ignoreTag: true, captureLocation: true });
    const position = loneBrace(pattern, message);
    return position === undefined
      ? { message }
      : { error: { position, reason: "UNMATCHED_CLOSING_BRACE (quote it: '}')" } };
  } catch (e) {
    const location = (e as { location?: { start: { offset: number } } }).location;
    return {
      error: {
        position: location?.start.offset ?? 0,
        reason: e instanceof Error ? e.message : String(e),
      },
    };
  }
}
