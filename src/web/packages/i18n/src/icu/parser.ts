import { parse, type MessageFormatElement } from '@formatjs/icu-messageformat-parser';

export type { MessageFormatElement };

export type ParseResult =
  | { message: MessageFormatElement[]; error?: undefined }
  | { message?: undefined; error: { position: number; reason: string } };

/** Parses an ICU message with the FormatJS parser, as `formatIcu` does: tags are literal text. */
export function parseIcu(pattern: string): ParseResult {
  try {
    return { message: parse(pattern, { ignoreTag: true, captureLocation: true }) };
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
