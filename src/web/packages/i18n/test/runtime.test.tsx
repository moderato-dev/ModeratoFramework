import { renderHook } from '@testing-library/react';
import type { ReactNode } from 'react';
import { afterEach, describe, expect, it } from 'vitest';
import {
  createI18n,
  defineNamespace,
  formatMessageKey,
  getTranslator,
  I18nProvider,
  icuFormat,
  pickLanguage,
  useFormat,
  useTranslation,
  type NoParameters,
} from '../src/index.js';

interface DemoMessages {
  'demo.title': NoParameters;
  'demo.count': { count: number };
  'demo.amount': { amount: number | null };
  'demo.only-in-english': NoParameters;
}

declare module '../src/index.js' {
  interface ResourceNamespaceMap {
    demo: DemoMessages;
  }
}

const demo = defineNamespace('demo', {
  en: () =>
    Promise.resolve({
      default: {
        'demo.title': 'Accounts',
        '@demo.title': { description: 'metadata, never a translation' },
        'demo.count': '{count, plural, one {# account} other {# accounts}}',
        'demo.amount': 'Balance {amount, number}',
        'demo.only-in-english': 'Only in English',
      },
    }),
  nl: () => ({
    'demo.title': 'Rekeningen',
    'demo.count': '{count, plural, one {# rekening} other {# rekeningen}}',
    'demo.amount': 'Saldo {amount, number}',
  }),
});

describe('createI18n', () => {
  it('formats ICU messages in the requested culture, also when the text comes from the parent language', async () => {
    const i18n = await createI18n({ language: 'nl-BE', namespaces: [demo] });
    const t = getTranslator(i18n, 'demo');

    expect(t('demo.count', { count: 1 })).toBe('1 rekening');
    expect(t('demo.count', { count: 1500 })).toBe('1.500 rekeningen');
    expect(t('demo.amount', { amount: 1234.5 })).toBe('Saldo 1.234,5');
  });

  it('falls back to the base language for a missing key', async () => {
    const i18n = await createI18n({ language: 'nl', namespaces: [demo] });
    expect(getTranslator(i18n, 'demo')('demo.only-in-english')).toBe('Only in English');
  });

  it('never returns metadata entries', async () => {
    const i18n = await createI18n({ language: 'en', namespaces: [demo] });
    expect(i18n.getResource('en', 'demo', '@demo.title')).toBeUndefined();
  });

  it('applies a runtime overlay over the baked-in texts', async () => {
    const i18n = await createI18n({
      language: 'nl',
      namespaces: [demo],
      overlay: (language) =>
        Promise.resolve(
          language === 'nl' ? { demo: { 'demo.title': 'Mijn rekeningen' } } : undefined,
        ),
    });
    expect(getTranslator(i18n, 'demo')('demo.title')).toBe('Mijn rekeningen');
  });

  it('does not let a parameter named count trigger i18next plural suffixes', async () => {
    const i18n = await createI18n({ language: 'en', namespaces: [demo] });
    expect(getTranslator(i18n, 'demo')('demo.count', { count: 2 })).toBe('2 accounts');
  });

  it('changes language at runtime', async () => {
    const i18n = await createI18n({ language: 'en', namespaces: [demo] });
    await i18n.changeLanguage('nl');
    expect(getTranslator(i18n, 'demo')('demo.title')).toBe('Rekeningen');
  });
});

describe('icuFormat', () => {
  /** The call i18next makes for each message. */
  function formatIn(language: string, pattern: string, values: Record<string, number>): unknown {
    const format = icuFormat() as unknown as {
      parse(res: string, options: { values: Record<string, number> }, lng: string): unknown;
    };
    return format.parse(pattern, { values }, language);
  }

  it('rejects a language that is not a BCP 47 locale instead of showing every message unformatted', () => {
    expect(() => formatIn('en_US', '{n, number}', { n: 1 })).toThrow(
      "'en_US' is not a BCP 47 locale",
    );
  });

  it('formats in a valid BCP 47 locale', () => {
    expect(formatIn('nl-BE', '{n, number}', { n: 1234.5 })).toBe('1.234,5');
  });
});

describe('useTranslation', () => {
  it('gives a typed translator for the namespace and the current language', async () => {
    const i18n = await createI18n({ language: 'en', namespaces: [demo] });
    const wrapper = ({ children }: { children: ReactNode }) => (
      <I18nProvider i18n={i18n}>{children}</I18nProvider>
    );
    const { result } = renderHook(() => useTranslation('demo'), { wrapper });

    expect(result.current.t('demo.count', { count: 3 })).toBe('3 accounts');
    expect(result.current.language).toBe('en');
    // @ts-expect-error: unknown key
    result.current.t('demo.unknown');
    // @ts-expect-error: parameters are required and typed
    result.current.t('demo.count');
  });
});

describe('pickLanguage', () => {
  it('picks the first preferred language that is supported, matching on the language part', () => {
    expect(pickLanguage(['en', 'nl', 'fr'], ['de-DE', 'nl-BE', 'en'])).toBe('nl-BE');
    expect(pickLanguage(['en', 'nl'], ['de-DE'])).toBe('en');
  });
});

describe('formatMessageKey', () => {
  const orders = defineNamespace('orders', {
    en: () => ({
      'orders.late': 'Due on {when, date}.',
      'orders.shared': 'from orders',
      'orders.max': 'At most {max, number}.',
    }),
  });
  const billing = defineNamespace('billing', { en: () => ({ 'orders.shared': 'from billing' }) });
  const make = (namespaces: ReturnType<typeof defineNamespace>[]) =>
    createI18n({ language: 'en-US', namespaces });

  it('formats an ISO date string parameter for a date argument', async () => {
    const i18n = await make([orders]);
    expect(formatMessageKey(i18n, 'orders.late', { when: '2026-03-04' })).toBe('Due on 3/4/2026.');
  });

  describe('west of UTC', () => {
    const zone = process.env.TZ;
    afterEach(() => {
      if (zone === undefined) {
        delete process.env.TZ;
      } else {
        process.env.TZ = zone;
      }
    });

    it('formats a date-only ISO string as that calendar day, not the day before', async () => {
      process.env.TZ = 'America/Los_Angeles';
      // A locale no other test formats with: the Intl formatters are memoized with the time zone they were created in.
      const i18n = await createI18n({ language: 'en-GB', namespaces: [orders] });
      expect(formatMessageKey(i18n, 'orders.late', { when: '2026-12-17' })).toBe(
        'Due on 17/12/2026.',
      );
    });
  });

  it('formats an ISO date string inside a plural or select option', async () => {
    const nested = defineNamespace('nested', {
      en: () => ({ 'nested.when': '{kind, select, a {Due on {when, date}.} other {none}}' }),
    });
    const i18n = await make([nested]);
    expect(formatMessageKey(i18n, 'nested.when', { kind: 'a', when: '2026-03-04' })).toBe(
      'Due on 3/4/2026.',
    );
  });

  it('returns undefined when an argument is missing, so the caller falls back to the detail', async () => {
    const i18n = await make([orders]);
    expect(formatMessageKey(i18n, 'orders.max', {})).toBeUndefined();
  });

  it('returns undefined for an unknown key', async () => {
    const i18n = await make([orders]);
    expect(formatMessageKey(i18n, 'orders.unknown')).toBeUndefined();
  });

  it('takes the first namespace that has the key', async () => {
    const i18n = await make([orders, billing]);
    expect(formatMessageKey(i18n, 'orders.shared')).toBe('from orders');
  });
});

describe('useFormat', () => {
  async function formatIn(language: string) {
    const i18n = await createI18n({ language, namespaces: [demo] });
    const wrapper = ({ children }: { children: ReactNode }) => (
      <I18nProvider i18n={i18n}>{children}</I18nProvider>
    );
    return renderHook(() => useFormat(), { wrapper }).result.current;
  }

  it('formats money from cents in the current language and the given currency', async () => {
    expect((await formatIn('en')).money(123_450, 'EUR')).toBe('€1,234.50');
    expect((await formatIn('nl-BE')).money(123_450, 'USD')).toBe('US$\u00a01.234,50');
  });
});
