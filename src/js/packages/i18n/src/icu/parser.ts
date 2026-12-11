import type {
  IcuArgument,
  IcuArgumentReference,
  IcuArgumentType,
  IcuMessage,
  IcuNode,
  IcuParseError,
  IcuParseResult,
  IcuPlural,
  IcuPluralCase,
  IcuSelect,
  IcuStyle,
  PluralCategory,
} from './ast.js';

/** Nesting limit, as the backend: deeper messages are rejected, not a stack overflow. */
export const maxDepth = 32;

const categories: readonly PluralCategory[] = ['zero', 'one', 'two', 'few', 'many', 'other'];
const isNameCharacter = (c: string): boolean => /[\p{L}\p{Nd}_]/u.test(c);
const isSelectKeyCharacter = (c: string): boolean => isNameCharacter(c) || c === '-';
const isWhiteSpace = (c: string): boolean => /\s/u.test(c);
const isDigit = (c: string): boolean => c >= '0' && c <= '9';

class Failure extends Error {
  constructor(readonly error: IcuParseError) {
    super(error.reason);
  }
}

/**
 * Parses the ICU subset of Moderato.Localization (a port of its `IcuParser`): text with apostrophe escaping
 * (DOUBLE_OPTIONAL), `{name}`, `{name, number[, integer|percent]}`, `{name, date|time[, short|medium|long|full]}`,
 * `{name, plural|selectordinal, [offset:N] =N {…} one {…} other {…}}` with `#`, `{name, select, key {…} other {…}}`.
 */
export function parseIcu(pattern: string): IcuParseResult {
  const parser = new Parser(pattern);
  try {
    const message = parser.parseMessage(false, false, 0);
    return { message, arguments: parser.argumentReferences };
  } catch (e) {
    if (e instanceof Failure) return { error: e.error };
    throw e;
  }
}

class Parser {
  private position = 0;
  readonly argumentReferences: IcuArgumentReference[] = [];

  constructor(private readonly text: string) {}

  private atEnd(): boolean {
    return this.position >= this.text.length;
  }

  private peek(): string {
    return this.text.charAt(this.position);
  }

  private fail(position: number, reason: string): never {
    throw new Failure({ position, reason });
  }

  parseMessage(isInPlural: boolean, isSubMessage: boolean, depth: number): IcuMessage {
    if (depth > maxDepth) this.fail(this.position, `Nested deeper than ${maxDepth} levels`);
    const nodes: IcuNode[] = [];
    let literal = '';
    const flush = (): void => {
      if (literal) nodes.push({ kind: 'text', text: literal });
      literal = '';
    };
    while (!this.atEnd()) {
      const c = this.peek();
      if (c === '{') {
        flush();
        nodes.push(this.parseArgument(isInPlural, depth));
      } else if (c === '}') {
        if (isSubMessage) break;
        this.fail(this.position, "Unmatched '}'; quote it as '}'");
      } else if (c === '#' && isInPlural) {
        flush();
        nodes.push({ kind: 'pound' });
        this.position++;
      } else if (c === "'") {
        literal += this.readApostrophe(isInPlural);
      } else {
        literal += c;
        this.position++;
      }
    }
    flush();
    return { nodes };
  }

  /** `''` is one apostrophe; before `{ } |` (or `#` in a plural) it quotes up to the next single apostrophe. */
  private readApostrophe(isInPlural: boolean): string {
    const next = this.text.charAt(this.position + 1);
    if (next === "'") {
      this.position += 2;
      return "'";
    }
    if (!(next === '{' || next === '}' || next === '|') && !(next === '#' && isInPlural)) {
      this.position++;
      return "'";
    }
    this.position++;
    let quoted = '';
    while (!this.atEnd()) {
      if (this.peek() === "'") {
        if (this.text.charAt(this.position + 1) === "'") {
          quoted += "'";
          this.position += 2;
          continue;
        }
        this.position++;
        return quoted;
      }
      quoted += this.peek();
      this.position++;
    }
    return quoted;
  }

  private parseArgument(isInPlural: boolean, depth: number): IcuNode {
    const start = this.position;
    this.position++;
    this.skipWhiteSpace();
    const nameStart = this.position;
    const name = this.read(isNameCharacter);
    if (!name) this.fail(this.position, "Expected a placeholder name (letters, digits, '_')");
    this.addArgument(name, nameStart);
    this.skipWhiteSpace();
    if (this.atEnd() || (this.peek() !== '}' && this.peek() !== ',')) this.fail(this.position, "Expected ',' or '}'");
    if (this.peek() === '}') {
      this.position++;
      return { kind: 'argument', name, type: 'simple', style: 'default' };
    }
    this.position++;
    this.skipWhiteSpace();
    const typeStart = this.position;
    const type = this.read(isNameCharacter);
    this.skipWhiteSpace();
    switch (type) {
      case 'number':
      case 'date':
      case 'time':
        return this.parseFormatted(name, type);
      case 'plural':
        return this.parsePlural(name, false, start, depth);
      case 'selectordinal':
        return this.parsePlural(name, true, start, depth);
      case 'select':
        return this.parseSelect(name, isInPlural, start, depth);
      case '':
        return this.fail(typeStart, 'Expected an argument type');
      default:
        return this.fail(
          typeStart,
          `Unsupported argument type '${type}'; use number, date, time, plural, selectordinal or select`,
        );
    }
  }

  private parseFormatted(name: string, type: Exclude<IcuArgumentType, 'simple'>): IcuArgument {
    if (this.atEnd() || (this.peek() !== '}' && this.peek() !== ',')) this.fail(this.position, "Expected ',' or '}'");
    if (this.peek() === '}') {
      this.position++;
      return { kind: 'argument', name, type, style: 'default' };
    }
    this.position++;
    this.skipWhiteSpace();
    const styleStart = this.position;
    while (!this.atEnd() && this.peek() !== '}') this.position++;
    if (this.atEnd()) this.fail(this.position, "Expected '}'");
    const styleText = this.text.slice(styleStart, this.position).trimEnd();
    this.position++;
    const numberStyles: Record<string, IcuStyle> = { integer: 'integer', percent: 'percent' };
    const dateStyles: Record<string, IcuStyle> = { short: 'short', medium: 'medium', long: 'long', full: 'full' };
    const style = Object.hasOwn(type === 'number' ? numberStyles : dateStyles, styleText)
      ? (type === 'number' ? numberStyles : dateStyles)[styleText]
      : undefined;
    if (!style)
      this.fail(
        styleStart,
        type === 'number'
          ? `Unsupported number style '${styleText}'; use integer or percent`
          : `Unsupported ${type} style '${styleText}'; use short, medium, long or full`,
      );
    return { kind: 'argument', name, type, style };
  }

  private parsePlural(name: string, isOrdinal: boolean, start: number, depth: number): IcuPlural {
    this.expect(',');
    this.skipWhiteSpace();
    let offset = 0;
    if (this.text.startsWith('offset:', this.position)) {
      this.position += 'offset:'.length;
      this.skipWhiteSpace();
      const numberStart = this.position;
      const value = this.readNumber();
      if (value === null) this.fail(numberStart, "Expected a number after 'offset:'");
      offset = value;
    }
    const cases: IcuPluralCase[] = [];
    const keys = new Set<string>();
    let other: IcuMessage | undefined;
    for (;;) {
      this.skipWhiteSpace();
      if (this.atEnd() || (this.peek() !== '}' && this.peek() !== '=' && !isNameCharacter(this.peek())))
        this.fail(this.position, "Expected a case or '}'");
      if (this.peek() === '}') {
        this.position++;
        break;
      }
      const keyStart = this.position;
      let exact: number | null = null;
      let category: PluralCategory = 'other';
      let key: string;
      if (this.peek() === '=') {
        this.position++;
        const numberStart = this.position;
        const value = this.readNumber();
        if (value === null) this.fail(numberStart, "Expected a number after '='");
        exact = value;
        key = `=${value}`;
      } else {
        key = this.read(isNameCharacter);
        const known = categories.find((c) => c === key);
        if (!known) this.fail(keyStart, `Unknown plural category '${key}'; use zero, one, two, few, many, other or =N`);
        category = known;
      }
      if (keys.has(key)) this.fail(keyStart, `Duplicate case '${key}'`);
      keys.add(key);
      const message = this.parseCaseMessage(true, depth);
      if (exact === null && category === 'other') other = message;
      else cases.push({ exact, category, message });
    }
    if (!other) this.fail(start, `${isOrdinal ? 'Selectordinal' : 'Plural'} needs an 'other' case`);
    return { kind: 'plural', name, isOrdinal, offset, cases, other };
  }

  private parseSelect(name: string, isInPlural: boolean, start: number, depth: number): IcuSelect {
    this.expect(',');
    const cases: { key: string; message: IcuMessage }[] = [];
    const keys = new Set<string>();
    let other: IcuMessage | undefined;
    for (;;) {
      this.skipWhiteSpace();
      if (this.atEnd() || (this.peek() !== '}' && !isSelectKeyCharacter(this.peek())))
        this.fail(this.position, "Expected a case or '}'");
      if (this.peek() === '}') {
        this.position++;
        break;
      }
      const keyStart = this.position;
      const key = this.read(isSelectKeyCharacter);
      if (keys.has(key)) this.fail(keyStart, `Duplicate case '${key}'`);
      keys.add(key);
      const message = this.parseCaseMessage(isInPlural, depth);
      if (key === 'other') other = message;
      else cases.push({ key, message });
    }
    if (!other) this.fail(start, "Select needs an 'other' case");
    return { kind: 'select', name, cases, other };
  }

  private parseCaseMessage(isInPlural: boolean, depth: number): IcuMessage {
    this.skipWhiteSpace();
    if (this.atEnd() || this.peek() !== '{') this.fail(this.position, "Expected '{'");
    this.position++;
    const message = this.parseMessage(isInPlural, true, depth + 1);
    if (this.atEnd()) this.fail(this.position, "Expected '}'");
    this.position++;
    return message;
  }

  private expect(expected: string): void {
    if (!this.atEnd() && this.peek() === expected) {
      this.position++;
      return;
    }
    this.fail(this.position, `Expected '${expected}'`);
  }

  /** Invariant decimal: optional '-', digits, optional fraction. */
  private readNumber(): number | null {
    const start = this.position;
    if (!this.atEnd() && this.peek() === '-') this.position++;
    const digitsStart = this.position;
    while (!this.atEnd() && (isDigit(this.peek()) || this.peek() === '.')) this.position++;
    const digits = this.text.slice(start, this.position);
    if (this.position === digitsStart || !/^-?(\d+\.?\d*|\.\d+)$/.test(digits)) {
      this.position = start;
      return null;
    }
    return Number(digits);
  }

  private read(predicate: (c: string) => boolean): string {
    const start = this.position;
    while (!this.atEnd() && predicate(this.peek())) this.position++;
    return this.text.slice(start, this.position);
  }

  private skipWhiteSpace(): void {
    while (!this.atEnd() && isWhiteSpace(this.peek())) this.position++;
  }

  private addArgument(name: string, position: number): void {
    if (!this.argumentReferences.some((a) => a.name === name)) this.argumentReferences.push({ name, position });
  }
}
