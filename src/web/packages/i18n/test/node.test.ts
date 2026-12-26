// @vitest-environment node
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync, cpSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  generateMessageTypes,
  namespaceFromPackageName,
  validateLocales,
} from '../src/node/index.js';
import { main } from '../src/node/cli.js';

interface SharedForm {
  name: string;
  pattern: string;
  form?: 'unformatted' | 'pound';
}

const forms = JSON.parse(
  readFileSync(
    new URL(
      '../../../../../tests/Shared/LocalizationContract/icu-formatting.json',
      import.meta.url,
    ),
    'utf8',
  ),
) as { forbidden: SharedForm[]; allowed: SharedForm[] };

const fixtures = fileURLToPath(new URL('./fixtures/', import.meta.url));
const valid = join(fixtures, 'valid');
const invalid = join(fixtures, 'invalid');

describe('generating message types from the base language', () => {
  const output = generateMessageTypes({
    namespace: 'accounts',
    source: 'en.json',
    messages: JSON.parse(readFileSync(join(valid, 'src/locales/en.json'), 'utf8')) as Record<
      string,
      unknown
    >,
  });

  it('emits one typed entry per key, without metadata entries', () => {
    expect(output).toContain('export interface AccountsMessages {');
    expect(output).toContain("'accounts.title': NoParameters;");
    expect(output).not.toContain("'@accounts.title'");
  });

  it('types plural parameters as numbers', () => {
    expect(output).toContain("'accounts.count': { count: number };");
  });

  it('types date parameters as Date or epoch milliseconds and simple ones as text, number or boolean', () => {
    expect(output).toContain(
      "'accounts.opened': { name: string | number | boolean | null; date: number | Date | null };",
    );
  });

  it('types select parameters with their keys for completion', () => {
    expect(output).toContain(
      "'accounts.status': { status: 'open' | 'closed' | (string & {}) | null };",
    );
  });

  it('documents each key with its base text and description', () => {
    expect(output).toContain('/** Accounts — Page title of the account list */');
  });

  it('registers the namespace for typed useTranslation', () => {
    expect(output).toContain("declare module '@moderato-dev/i18n' {");
    expect(output).toContain('accounts: AccountsMessages;');
  });

  it('narrows a parameter used as simple text and as a plural to a number', () => {
    const text = generateMessageTypes({
      namespace: 'x',
      source: 'en.json',
      messages: { k: '{n} {n, plural, one {item} other {items}}' },
    });
    expect(text).toContain("'k': { n: number };");
  });

  it('rejects an invalid base message, naming key and position', () => {
    expect(() =>
      generateMessageTypes({ namespace: 'x', source: 'en.json', messages: { k: 'Hi {name' } }),
    ).toThrow(/en\.json: 'k' at 3: EXPECT_ARGUMENT_CLOSING_BRACE/);
  });

  it('derives the namespace from the package name', () => {
    expect(namespaceFromPackageName('@acme/features-customer-care')).toBe('customer-care');
    expect(namespaceFromPackageName('@acme/web')).toBe('web');
  });
});

describe('validating other languages against the base', () => {
  it('accepts complete, valid translations', () => {
    const result = validateLocales({ dir: join(valid, 'src/locales'), baseLanguage: 'en' });
    expect(result.errors).toEqual([]);
  });

  it('reports missing keys, extra keys, invalid ICU, placeholder mismatches, metadata outside the base and broken JSON', () => {
    const { errors } = validateLocales({ dir: join(invalid, 'src/locales'), baseLanguage: 'en' });
    const messages = errors.map((e) => `${e.file}: ${e.message}`);
    expect(messages).toEqual(
      expect.arrayContaining([
        "nl.json: missing key 'accounts.greeting'",
        "nl.json: extra key 'accounts.extra' (not in en.json)",
        expect.stringMatching(
          /^nl\.json: 'accounts\.count' is not valid ICU at \d+: MISSING_OTHER_CLAUSE/,
        ),
        "nl.json: metadata '@accounts.title' belongs in en.json only",
        "fr.json: 'accounts.greeting' has placeholders {nom}; en.json has {name}",
        expect.stringMatching(/^de\.json: not valid JSON/),
      ]),
    );
  });

  it('reports keys no source file uses', () => {
    const { warnings } = validateLocales({
      dir: join(valid, 'src/locales'),
      baseLanguage: 'en',
      sources: join(valid, 'src'),
    });
    expect(warnings.map((w) => w.message)).toEqual(["unused key 'accounts.balance'"]);
  });

  it('counts only a t() call with a dotted prefix, not any template literal or a bare word', () => {
    const dir = mkdtempSync(join(tmpdir(), 'moderato-i18n-dynamic-'));
    try {
      writeFileSync(
        join(dir, 'en.json'),
        JSON.stringify({ 'state.open': 'Open', 'status.new': 'New', stage: 'Stage' }),
      );
      writeFileSync(
        join(dir, 'Uses.tsx'),
        'export const url = (s: string) => `state.${s}`;\nexport const label = (s: string) => t(`st${s}`);\n',
      );
      const { warnings } = validateLocales({ dir, baseLanguage: 'en', sources: dir });
      expect(warnings.map((w) => w.message)).toEqual([
        "unused key 'state.open'",
        "unused key 'status.new'",
        "unused key 'stage'",
      ]);
    } finally {
      rmSync(dir, { recursive: true, force: true });
    }
  });

  it('counts keys behind a template-literal prefix as used, so enum labels are not reported', () => {
    const dir = mkdtempSync(join(tmpdir(), 'moderato-i18n-dynamic-'));
    try {
      writeFileSync(
        join(dir, 'en.json'),
        JSON.stringify({ 'state.open': 'Open', 'state.closed': 'Closed', 'other.key': 'Other' }),
      );
      writeFileSync(
        join(dir, 'Uses.tsx'),
        'export const label = (s: string) => t(`state.${s}`);\n',
      );
      const { warnings } = validateLocales({ dir, baseLanguage: 'en', sources: dir });
      expect(warnings.map((w) => w.message)).toEqual(["unused key 'other.key'"]);
    } finally {
      rmSync(dir, { recursive: true, force: true });
    }
  });
});

describe('validating messages shared with the backend', () => {
  let root = '';
  afterEach(() => {
    rmSync(root, { recursive: true, force: true });
  });

  const write = (path: string, content: unknown): void => {
    mkdirSync(dirname(join(root, path)), { recursive: true });
    writeFileSync(join(root, path), JSON.stringify(content));
  };
  const backend = 'src/Catalog/Catalog.Domain.Shared/locales';
  const web = 'src/web/features/catalog';
  const validate = (backendText: string, text: string, translation = text): string[] => {
    root = mkdtempSync(join(tmpdir(), 'moderato-i18n-shared-'));
    write(`${backend}/en.json`, { 'halls.full': backendText });
    write(`${web}/en.json`, { 'halls.full': text });
    write(`${web}/nl.json`, { 'halls.full': translation });
    return validateLocales({
      dir: join(root, web),
      baseLanguage: 'en',
      shared: [join(root, backend)],
    }).errors.map((e) => `${e.file}: ${e.message}`);
  };

  it.each(forms.forbidden)('rejects a $name', ({ pattern, form }) => {
    const errors = validate('Full', pattern);
    expect(errors).toHaveLength(2);
    expect(errors[0]).toContain(form === 'pound' ? "'#' in a select" : 'write {');
  });

  it.each(forms.allowed)('accepts a $name', ({ pattern }) => {
    expect(validate('Full', pattern)).toEqual([]);
  });

  it('takes the format of a placeholder from the backend message', () => {
    expect(validate('Holds {max, plural, one {# seat} other {# seats}}', 'At most {max}')).toEqual([
      "en.json: 'halls.full' is shared with the backend, which formats {max} differently: write {max, number}",
      "nl.json: 'halls.full' is shared with the backend, which formats {max} differently: write {max, number}",
    ]);
  });

  it('takes the format of a placeholder in a translation from the base message', () => {
    expect(validate('Full', 'From {day, date}', 'Vanaf {day}')).toEqual([
      expect.stringMatching(/^nl\.json: .*write \{day, date\}$/),
    ]);
  });

  it('leaves frontend-only messages alone', () => {
    root = mkdtempSync(join(tmpdir(), 'moderato-i18n-shared-'));
    write(`${backend}/en.json`, { 'halls.full': 'Full' });
    write(`${web}/en.json`, { mine: '{n} of {n, number, ::compact-short}' });
    const { errors } = validateLocales({
      dir: join(root, web),
      baseLanguage: 'en',
      shared: [join(root, backend)],
    });
    expect(errors).toEqual([]);
  });

  it('the CLI finds the modules of the app from its languages.json', () => {
    root = mkdtempSync(join(tmpdir(), 'moderato-i18n-shared-'));
    write('languages.json', { base: 'en', extra: [] });
    write('src/Catalog/Catalog.Domain.Shared/Halls/locales/en.json', {
      'halls.full': '{max, number} seats',
    });
    write(`${web}/package.json`, { name: '@acme/features-catalog' });
    write(`${web}/src/locales/en.json`, { 'halls.full': 'Only {max}' });
    vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    const error = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    expect(main(['validate', '--cwd', join(root, web)])).toBe(1);
    expect(error.mock.calls.flat().join('\n')).toContain('write {max, number}');
  });
});

describe('the moderato-i18n CLI', () => {
  let work = '';
  afterEach(() => {
    if (work) {
      rmSync(work, { recursive: true, force: true });
    }
  });
  const copyValid = (): string => {
    work = mkdtempSync(join(tmpdir(), 'moderato-i18n-'));
    cpSync(valid, work, { recursive: true });
    return work;
  };

  it('generate writes messages.gen.ts next to the locales, namespace from package.json', () => {
    const dir = copyValid();
    vi.spyOn(console, 'log').mockImplementation(() => undefined);
    expect(main(['generate', '--cwd', dir])).toBe(0);
    expect(readFileSync(join(dir, 'src/locales/messages.gen.ts'), 'utf8')).toContain(
      'accounts: AccountsMessages;',
    );
  });

  it('check fails when the generated file is out of date, and passes after generate', () => {
    const dir = copyValid();
    vi.spyOn(console, 'log').mockImplementation(() => undefined);
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    expect(main(['check', '--cwd', dir])).toBe(1);
    main(['generate', '--cwd', dir]);
    expect(main(['check', '--cwd', dir])).toBe(0);
    writeFileSync(
      join(dir, 'src/locales/en.json'),
      JSON.stringify({ 'accounts.title': 'Changed {x}' }),
    );
    expect(main(['check', '--cwd', dir])).toBe(1);
  });

  it('validate exits 1 on errors and prints them', () => {
    const error = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    expect(main(['validate', '--cwd', invalid])).toBe(1);
    expect(error.mock.calls.flat().join('\n')).toContain("missing key 'accounts.greeting'");
  });

  it('takes the base language from the nearest languages.json above the package (the app list)', () => {
    work = mkdtempSync(join(tmpdir(), 'moderato-i18n-app-'));
    const dir = join(work, 'src/web/features/accounts');
    cpSync(valid, dir, { recursive: true });
    writeFileSync(join(work, 'languages.json'), JSON.stringify({ base: 'nl', extra: ['en'] }));
    writeFileSync(
      join(dir, 'src/locales/nl.json'),
      JSON.stringify({ 'accounts.title': 'Rekeningen' }),
    );
    vi.spyOn(console, 'log').mockImplementation(() => undefined);
    expect(main(['generate', '--cwd', dir])).toBe(0);
    expect(readFileSync(join(dir, 'src/locales/messages.gen.ts'), 'utf8')).toContain(
      'from nl.json',
    );
  });

  it('prints usage for an unknown command', () => {
    const error = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    expect(main(['nope'])).toBe(2);
    expect(error.mock.calls.flat().join('\n')).toContain('Usage');
  });
});
